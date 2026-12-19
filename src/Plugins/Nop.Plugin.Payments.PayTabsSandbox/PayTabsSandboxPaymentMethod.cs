using Microsoft.AspNetCore.Http;
using Nop.Core;
using Nop.Core.Domain.Orders;
using Nop.Core.Domain.Payments;
using Nop.Services.Configuration;
using Nop.Services.Helpers;
using Nop.Services.Payments;
using Nop.Services.Plugins;

namespace Nop.Plugin.Payments.PayTabsSandbox;

public sealed class PayTabsSandboxPaymentMethod(
    PayTabsSandboxSettings settings,
    PayTabsSandboxGateway gateway,
    IWorkContext workContext,
    IHttpContextAccessor httpContextAccessor,
    IWebHelper webHelper,
    ISettingService settingService) : BasePlugin, IPaymentMethod
{
    public const string SystemName = "Payments.PayTabsSandbox";
    public const string CurrencyCode = "JOD";

    public bool SupportCapture => false;
    public bool SupportPartiallyRefund => false;
    public bool SupportRefund => false;
    public bool SupportVoid => false;
    public RecurringPaymentType RecurringPaymentType => RecurringPaymentType.NotSupported;
    public PaymentMethodType PaymentMethodType => PaymentMethodType.Redirection;
    public bool SkipPaymentInfo => true;

    public async Task<bool> HidePaymentMethodAsync(IList<ShoppingCartItem> cart) =>
        !settings.IsConfigured() || (await workContext.GetWorkingCurrencyAsync()).CurrencyCode != CurrencyCode;

    public async Task<ProcessPaymentResult> ProcessPaymentAsync(ProcessPaymentRequest request)
    {
        var result = new ProcessPaymentResult { NewPaymentStatus = PaymentStatus.Pending };
        if (await HidePaymentMethodAsync([]))
            result.AddError("PayTabs Sandbox requires a test profile and Jordanian dinar (JOD).");
        return result;
    }

    public async Task PostProcessPaymentAsync(PostProcessPaymentRequest request)
    {
        var order = request.Order;
        await gateway.RememberOriginAsync(order, webHelper.GetStoreLocation());
        var checkoutUrl = await gateway.BeginCheckoutAsync(order);
        var resultUrl = checkoutUrl ?? webHelper.GetStoreLocation() + $"paytabs-sandbox/status/{order.OrderGuid:N}";
        httpContextAccessor.HttpContext.Response.Redirect(resultUrl);
    }

    public Task<bool> CanRePostProcessPaymentAsync(Order order) => Task.FromResult(
        settings.IsConfigured() && order.PaymentStatus == PaymentStatus.Pending && order.OrderStatus != OrderStatus.Cancelled &&
        order.CustomerCurrencyCode == CurrencyCode);

    public async Task<string> GetPaymentMethodDescriptionAsync() =>
        (await workContext.GetWorkingLanguageAsync()).LanguageCulture.StartsWith("ar", StringComparison.OrdinalIgnoreCase)
            ? "بوابة PayTabs التجريبية. استخدم بطاقة اختبار."
            : "PayTabs test checkout. Use a test card.";

    public Task<decimal> GetAdditionalHandlingFeeAsync(IList<ShoppingCartItem> cart) => Task.FromResult(0m);
    public Task<IList<string>> ValidatePaymentFormAsync(IFormCollection form) => Task.FromResult<IList<string>>([]);
    public Task<ProcessPaymentRequest> GetPaymentInfoAsync(IFormCollection form) => Task.FromResult(new ProcessPaymentRequest());
    public Type GetPublicViewComponent() => null;
    public override string GetConfigurationPageUrl() => webHelper.GetStoreLocation() + "Admin/PayTabsSandbox/Configure";

    public override async Task UninstallAsync()
    {
        await settingService.DeleteSettingAsync<PayTabsSandboxSettings>();
        await base.UninstallAsync();
    }

    public Task<CapturePaymentResult> CaptureAsync(CapturePaymentRequest request) =>
        Task.FromResult(new CapturePaymentResult { Errors = ["Capture is not available for PayTabs Sandbox."] });
    public Task<RefundPaymentResult> RefundAsync(RefundPaymentRequest request) =>
        Task.FromResult(new RefundPaymentResult { Errors = ["Use the PayTabs test dashboard for sandbox refunds."] });
    public Task<VoidPaymentResult> VoidAsync(VoidPaymentRequest request) =>
        Task.FromResult(new VoidPaymentResult { Errors = ["Void is not available for PayTabs Sandbox."] });
    public Task<ProcessPaymentResult> ProcessRecurringPaymentAsync(ProcessPaymentRequest request) =>
        Task.FromResult(new ProcessPaymentResult { Errors = ["Recurring payments are not supported."] });
    public Task<CancelRecurringPaymentResult> CancelRecurringPaymentAsync(CancelRecurringPaymentRequest request) =>
        Task.FromResult(new CancelRecurringPaymentResult { Errors = ["Recurring payments are not supported."] });
}
