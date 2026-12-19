using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Nop.Core;
using Nop.Core.Caching;
using Nop.Core.Domain.Orders;
using Nop.Core.Domain.Payments;
using Nop.Core.Domain.Shipping;
using Nop.Services.Common;
using Nop.Services.Logging;
using Nop.Services.Orders;
using Nop.Services.Security;
using Nop.Services.Stores;

namespace Nop.Plugin.Payments.PayTabsSandbox;

public sealed class PayTabsSandboxGateway(
    HttpClient client,
    PayTabsSandboxSettings settings,
    IEncryptionService encryptionService,
    IOrderService orderService,
    IOrderProcessingService orderProcessingService,
    IGenericAttributeService attributes,
    IStoreService storeService,
    IWorkContext workContext,
    ILocker locker,
    ILogger logger)
{
    public const string Host = "secure-jordan.paytabs.com";
    public const string RoutePrefix = "paytabs-sandbox";
    private const string CheckoutUrlAttribute = "PayTabsSandbox.CheckoutUrl";
    private const string OriginAttribute = "PayTabsSandbox.Origin";
    private const string PaymentOutcomeAttribute = "PayTabsSandbox.PaymentOutcome";

    /// <summary>
    /// PayTabs can only send the browser back to the public store URL. When checkout started on a local address
    /// (https://localhost while developing), the shopper's cookies live there, so remember it to finish the return.
    /// </summary>
    public async Task RememberOriginAsync(Order order, string storeLocation)
    {
        var origin = Uri.TryCreate(storeLocation, UriKind.Absolute, out var uri) && uri.IsLoopback && uri.Scheme == Uri.UriSchemeHttps
            ? uri.GetLeftPart(UriPartial.Authority) + "/"
            : null;
        await attributes.SaveAttributeAsync(order, OriginAttribute, origin);
    }

    /// <summary>The local origin the order's checkout started on, or null; only https loopback URLs are ever returned.</summary>
    public async Task<Uri> GetOriginAsync(Order order)
    {
        var value = await attributes.GetAttributeAsync<string>(order, OriginAttribute);
        return Uri.TryCreate(value, UriKind.Absolute, out var uri) && uri.IsLoopback && uri.Scheme == Uri.UriSchemeHttps &&
            string.IsNullOrEmpty(uri.UserInfo) ? uri : null;
    }
    private const string CurrencyCode = PayTabsSandboxPaymentMethod.CurrencyCode;

    public static bool IsTestReference(string reference) =>
        reference is { Length: >= 4 and <= 40 } && reference.StartsWith("TST", StringComparison.Ordinal) &&
        reference.AsSpan(3).IndexOfAnyExceptInRange('0', '9') < 0;

    private static bool IsSandboxOrder(Order order) => order is not null &&
        order.PaymentMethodSystemName == PayTabsSandboxPaymentMethod.SystemName && order.CustomerCurrencyCode == CurrencyCode;

    private static decimal Amount(Order order) => decimal.Round(order.OrderTotal * order.CurrencyRate, 3, MidpointRounding.AwayFromZero);

    private static bool IsHostedPage(string url) => Uri.TryCreate(url, UriKind.Absolute, out var uri) &&
        uri.Scheme == Uri.UriSchemeHttps && uri.Host == Host && uri.IsDefaultPort && string.IsNullOrEmpty(uri.UserInfo) &&
        uri.AbsolutePath.StartsWith("/payment/page/", StringComparison.Ordinal);

    public async Task<string> BeginCheckoutAsync(Order order)
    {
        if (!settings.IsConfigured() || !IsSandboxOrder(order) || Amount(order) <= 0)
            return null;

        var store = await storeService.GetStoreByIdAsync(order.StoreId);
        if (!Uri.TryCreate(store?.Url?.TrimEnd('/') + "/", UriKind.Absolute, out var storeUrl) ||
            storeUrl.Scheme != Uri.UriSchemeHttps || storeUrl.IsLoopback)
        {
            await logger.WarningAsync("PayTabs Sandbox requires the store's public HTTPS URL.");
            return null;
        }

        string checkoutUrl = null;
        await locker.PerformActionWithLockAsync($"paytabs-sandbox:{order.OrderGuid:N}", TimeSpan.FromMinutes(1), async () =>
        {
            var currentOrder = await orderService.GetOrderByGuidAsync(order.OrderGuid);
            if (!IsSandboxOrder(currentOrder) || currentOrder.PaymentStatus != PaymentStatus.Pending || currentOrder.OrderStatus == OrderStatus.Cancelled)
                return;

            var existingUrl = await attributes.GetAttributeAsync<string>(currentOrder, CheckoutUrlAttribute);
            var status = await GetPaymentOutcomeAsync(currentOrder);
            if (status is not ("C" or "D" or "E" or "X" or "V") && IsTestReference(currentOrder.AuthorizationTransactionId) && IsHostedPage(existingUrl))
            {
                checkoutUrl = existingUrl;
                return;
            }

            var language = await workContext.GetWorkingLanguageAsync();
            var transaction = await SendAsync("payment/request", new
            {
                profile_id = settings.TestProfileId,
                tran_type = "sale",
                tran_class = "ecom",
                cart_id = currentOrder.OrderGuid.ToString("N"),
                cart_currency = CurrencyCode,
                cart_amount = Amount(currentOrder),
                cart_description = $"Madar Med sandbox order {currentOrder.CustomOrderNumber}",
                paypage_lang = language.LanguageCulture.StartsWith("ar", StringComparison.OrdinalIgnoreCase) ? "ar" : "en",
                payment_methods = new[] { "creditcard" },
                hide_shipping = currentOrder.ShippingStatus == ShippingStatus.ShippingNotRequired,
                callback = new Uri(storeUrl, $"{RoutePrefix}/callback").AbsoluteUri,
                @return = new Uri(storeUrl, $"{RoutePrefix}/return/{currentOrder.OrderGuid:N}").AbsoluteUri
            });

            if (!IsTestReference(transaction?.Reference) || !IsHostedPage(transaction.RedirectUrl))
            {
                await logger.WarningAsync($"PayTabs did not return a valid sandbox checkout for order {currentOrder.Id}.");
                return;
            }

            currentOrder.AuthorizationTransactionId = transaction.Reference;
            await orderService.UpdateOrderAsync(currentOrder);
            await attributes.SaveAttributeAsync(currentOrder, CheckoutUrlAttribute, transaction.RedirectUrl);
            checkoutUrl = transaction.RedirectUrl;
        });

        return checkoutUrl;
    }

    public bool VerifyCallback(string body, string signature)
    {
        if (!settings.IsConfigured() || signature is not { Length: 64 } || !signature.All(Uri.IsHexDigit))
            return false;

        var computedHash = HMACSHA256.HashData(Encoding.UTF8.GetBytes(GetServerKey()), Encoding.UTF8.GetBytes(body));
        return CryptographicOperations.FixedTimeEquals(computedHash, Convert.FromHexString(signature));
    }

    public enum Confirmation { Invalid, Unpaid, Verified, Retry }

    public async Task<string> GetPaymentOutcomeAsync(Order order)
    {
        var result = await attributes.GetAttributeAsync<string>(order, PaymentOutcomeAttribute);
        var prefix = order.AuthorizationTransactionId + ":";
        return result?.StartsWith(prefix, StringComparison.Ordinal) == true ? result[prefix.Length..] : null;
    }

    public async Task<Confirmation> ConfirmAsync(Guid orderGuid, string reference)
    {
        if (!settings.IsConfigured() || !IsTestReference(reference))
            return Confirmation.Invalid;

        var order = await orderService.GetOrderByGuidAsync(orderGuid);
        if (!IsSandboxOrder(order) || order.AuthorizationTransactionId != reference)
            return Confirmation.Invalid;

        if (order.PaymentStatus == PaymentStatus.Paid)
            return Confirmation.Verified;

        var transaction = await SendAsync("payment/query", new { profile_id = settings.TestProfileId, tran_ref = reference });
        if (transaction is null)
            return Confirmation.Retry;

        if (transaction.Reference != reference || transaction.CartId != orderGuid.ToString("N") ||
            transaction.Currency != CurrencyCode || transaction.Amount != Amount(order) ||
            !string.Equals(transaction.Type, "sale", StringComparison.OrdinalIgnoreCase))
            return Confirmation.Invalid;

        if (transaction.Result?.Status != "A")
        {
            if (transaction.Result?.Status is "C" or "D" or "E" or "X" or "V" or "H" or "P")
                await attributes.SaveAttributeAsync(order, PaymentOutcomeAttribute, $"{reference}:{transaction.Result.Status}");
            return Confirmation.Unpaid;
        }

        var confirmed = false;
        var acquired = await locker.PerformActionWithLockAsync($"paytabs-sandbox:{orderGuid:N}", TimeSpan.FromMinutes(1), async () =>
        {
            var currentOrder = await orderService.GetOrderByGuidAsync(orderGuid);
            if (!IsSandboxOrder(currentOrder) || currentOrder.AuthorizationTransactionId != reference ||
                Amount(currentOrder) != transaction.Amount || currentOrder.OrderStatus == OrderStatus.Cancelled)
                return;

            if (orderProcessingService.CanMarkOrderAsPaid(currentOrder))
            {
                currentOrder.CaptureTransactionId = reference;
                await orderProcessingService.MarkOrderAsPaidAsync(currentOrder);
            }

            confirmed = currentOrder.PaymentStatus == PaymentStatus.Paid;
        });

        return !acquired ? Confirmation.Retry : confirmed ? Confirmation.Verified : Confirmation.Invalid;
    }

    private string GetServerKey() => encryptionService.DecryptText(settings.EncryptedTestServerKey);

    private async Task<PayTabsTransaction> SendAsync(string path, object payload)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, path) { Content = JsonContent.Create(payload) };
        request.Headers.TryAddWithoutValidation("Authorization", GetServerKey());

        try
        {
            using var response = await client.SendAsync(request);
            if (!response.IsSuccessStatusCode)
            {
                await logger.WarningAsync($"PayTabs Sandbox {path} returned HTTP {(int)response.StatusCode}.");
                return null;
            }

            return await response.Content.ReadFromJsonAsync<PayTabsTransaction>();
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException or JsonException)
        {
            await logger.WarningAsync($"PayTabs Sandbox {path} could not be verified ({exception.GetType().Name}).");
            return null;
        }
    }

    private sealed record PayTabsTransaction(
        [property: JsonPropertyName("tran_ref")] string Reference,
        [property: JsonPropertyName("tran_type")] string Type,
        [property: JsonPropertyName("cart_id")] string CartId,
        [property: JsonPropertyName("cart_currency")] string Currency,
        [property: JsonPropertyName("cart_amount"), JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)] decimal Amount,
        [property: JsonPropertyName("redirect_url")] string RedirectUrl,
        [property: JsonPropertyName("payment_result")] PaymentResult Result);

    private sealed record PaymentResult([property: JsonPropertyName("response_status")] string Status);
}
