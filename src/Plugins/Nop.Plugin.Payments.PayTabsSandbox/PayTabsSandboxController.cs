using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Nop.Core;
using Nop.Core.Domain.Payments;
using Nop.Core.Http;
using Nop.Services.Messages;
using Nop.Services.Orders;
using Nop.Web.Framework.Controllers;

namespace Nop.Plugin.Payments.PayTabsSandbox;

[Route(PayTabsSandboxGateway.RoutePrefix)]
public sealed class PayTabsSandboxController(
    PayTabsSandboxGateway gateway,
    IOrderService orderService,
    IWorkContext workContext,
    INotificationService notifications) : BasePluginController
{
    [HttpPost("callback")]
    [IgnoreAntiforgeryToken]
    [RequestSizeLimit(16384)]
    public async Task<IActionResult> Callback()
    {
        using var reader = new StreamReader(Request.Body);
        var body = await reader.ReadToEndAsync(HttpContext.RequestAborted);
        if (!gateway.VerifyCallback(body, Request.Headers["Signature"].ToString()))
            return Unauthorized();

        string reference;
        Guid orderGuid;
        try
        {
            using var transaction = JsonDocument.Parse(body);
            var payload = transaction.RootElement;
            if (!payload.TryGetProperty("cart_id", out var cartId) || cartId.ValueKind != JsonValueKind.String ||
                !Guid.TryParseExact(cartId.GetString(), "N", out orderGuid) ||
                !payload.TryGetProperty("tran_ref", out var tranRef) || tranRef.ValueKind != JsonValueKind.String)
                return BadRequest();

            reference = tranRef.GetString();
        }
        catch (JsonException)
        {
            return BadRequest();
        }

        var result = await gateway.ConfirmAsync(orderGuid, reference);
        return result switch
        {
            PayTabsSandboxGateway.Confirmation.Retry => StatusCode(503),
            PayTabsSandboxGateway.Confirmation.Invalid => BadRequest(),
            _ => NoContent()
        };
    }

    [HttpPost("return/{orderGuid:guid}")]
    [IgnoreAntiforgeryToken]
    [RequestSizeLimit(16384)]
    public async Task<IActionResult> Return(Guid orderGuid)
    {
        // PayTabs posts back cross-site, so the browser omits the shopper's SameSite=Lax cookies and nopCommerce
        // would answer with a fresh guest cookie that replaces the buyer's. Keep the buyer's cookies untouched.
        Response.OnStarting(() =>
        {
            Response.Headers.Remove(Microsoft.Net.Http.Headers.HeaderNames.SetCookie);
            return Task.CompletedTask;
        });

        if (Request.HasFormContentType)
        {
            // A return can trigger reconciliation, but the authenticated transaction query decides whether the order was paid.
            var form = await Request.ReadFormAsync(HttpContext.RequestAborted);
            await gateway.ConfirmAsync(orderGuid, form["tranRef"].ToString());
        }

        // 303 makes the browser follow with a top-level GET, which carries the buyer's Lax cookies again.
        Response.Headers.Location = Url.Action(nameof(Status), new { orderGuid });
        return StatusCode(StatusCodes.Status303SeeOther);
    }

    [HttpGet("status/{orderGuid:guid}")]
    public async Task<IActionResult> Status(Guid orderGuid)
    {
        var order = await orderService.GetOrderByGuidAsync(orderGuid);
        if (order is null || order.PaymentMethodSystemName != PayTabsSandboxPaymentMethod.SystemName)
            return NotFound();

        var customer = await workContext.GetCurrentCustomerAsync();
        var ar = (await workContext.GetWorkingLanguageAsync()).LanguageCulture.StartsWith("ar", StringComparison.OrdinalIgnoreCase);
        var paid = order.PaymentStatus == PaymentStatus.Paid;

        if (order.CustomerId != customer.Id)
        {
            // Checkout started on a local address: send the browser back there, where the shopper's session lives.
            var origin = await gateway.GetOriginAsync(order);
            if (origin is not null && !string.Equals(origin.Authority, Request.Host.Value, StringComparison.OrdinalIgnoreCase))
                return Redirect(new Uri(origin, $"{PayTabsSandboxGateway.RoutePrefix}/status/{orderGuid:D}").AbsoluteUri);

            // The browser came back without the session that placed the order (for example the order was placed on
            // another address of the store, or the sign-in expired). Say what happened instead of a 404, and reveal
            // nothing beyond the order number, which the unguessable order GUID already vouches for.
            var number = order.CustomOrderNumber;
            if (paid)
                notifications.SuccessNotification(ar
                    ? $"تم تأكيد الدفع للطلب رقم {number}. بعتنالك التفاصيل على الإيميل، وبتقدر تشوف الطلب بعد تسجيل الدخول."
                    : $"Payment confirmed for order #{number}. We've emailed you the details; sign in to view the order.");
            else
                notifications.WarningNotification(ar
                    ? $"الدفع للطلب رقم {number} لسا بانتظار التأكيد. سجّل دخولك وراجع حالة الطلب."
                    : $"Payment for order #{number} is awaiting confirmation. Sign in to check the order status.");
            return RedirectToRoute(NopRouteNames.General.HOMEPAGE);
        }

        if (paid)
            return RedirectToRoute(NopRouteNames.Standard.CHECKOUT_COMPLETED, new { orderId = order.Id });

        var state = (await gateway.GetPaymentOutcomeAsync(order)) switch
        {
            "C" or "V" => "cancelled",
            "D" or "E" or "X" => "failed",
            _ => "pending"
        };
        var (title, description) = (state, ar) switch
        {
            ("cancelled", true) => ("تم إلغاء الدفع", "الطلب محفوظ. افتح تفاصيله لإعادة المحاولة."),
            ("cancelled", false) => ("Payment cancelled", "Your order has been saved. Open the order details to try again."),
            ("failed", true) => ("الدفع ما اكتمل", "ما تم تأكيد الدفع. راجع تفاصيل الطلب لإعادة المحاولة."),
            ("failed", false) => ("Payment unsuccessful", "Payment was not confirmed. Open the order details to retry."),
            (_, true) => ("بانتظار تأكيد الدفع", "حدّث الحالة بعد لحظات أو تابع من تفاصيل الطلب."),
            _ => ("Waiting for payment confirmation", "Check again in a moment or follow the status in your order details.")
        };
        return View("~/Plugins/Payments.PayTabsSandbox/Views/Status.cshtml", new PayTabsSandboxStatusPage(order.Id, order.CustomOrderNumber,
            orderGuid, state, title, description, ar));
    }
}

public sealed record PayTabsSandboxStatusPage(int OrderId, string OrderNumber, Guid OrderGuid, string State,
    string Title, string Description, bool Arabic);
