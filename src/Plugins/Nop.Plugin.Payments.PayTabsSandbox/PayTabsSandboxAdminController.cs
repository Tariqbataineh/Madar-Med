using Microsoft.AspNetCore.Mvc;
using Nop.Services.Configuration;
using Nop.Services.Messages;
using Nop.Services.Security;
using Nop.Web.Framework;
using Nop.Web.Framework.Controllers;
using Nop.Web.Framework.Mvc.Filters;

namespace Nop.Plugin.Payments.PayTabsSandbox;

[AuthorizeAdmin]
[Area(AreaNames.ADMIN)]
[AutoValidateAntiforgeryToken]
[Route("Admin/PayTabsSandbox/[action]")]
public sealed class PayTabsSandboxAdminController(
    ISettingService settingService,
    IEncryptionService encryptionService,
    INotificationService notifications) : BasePluginController
{
    [HttpGet]
    [CheckPermission(StandardPermission.Configuration.MANAGE_PAYMENT_METHODS)]
    public async Task<IActionResult> Configure()
    {
        var settings = await settingService.LoadSettingAsync<PayTabsSandboxSettings>();
        return View("~/Plugins/Payments.PayTabsSandbox/Views/Configure.cshtml", settings.TestProfileId);
    }

    [HttpPost]
    [CheckPermission(StandardPermission.Configuration.MANAGE_PAYMENT_METHODS)]
    public async Task<IActionResult> Configure(int testProfileId, string testServerKey)
    {
        var key = testServerKey?.Trim();
        if (testProfileId <= 0 || string.IsNullOrWhiteSpace(key) || key.Length > 256 || key.Any(char.IsWhiteSpace))
        {
            notifications.ErrorNotification("Enter the profile ID and API server key from the PayTabs Jordan Test profile.");
            return RedirectToAction(nameof(Configure));
        }

        await settingService.SaveSettingAsync(new PayTabsSandboxSettings
        {
            TestProfileId = testProfileId,
            EncryptedTestServerKey = encryptionService.EncryptText(key)
        });
        notifications.SuccessNotification("PayTabs Sandbox settings saved. Enable the method under Payment methods to test a JOD order.");
        return RedirectToAction(nameof(Configure));
    }
}
