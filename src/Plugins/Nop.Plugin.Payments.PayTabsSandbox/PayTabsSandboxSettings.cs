using Nop.Core.Configuration;

namespace Nop.Plugin.Payments.PayTabsSandbox;

public sealed class PayTabsSandboxSettings : ISettings
{
    public int TestProfileId { get; set; }
    public string EncryptedTestServerKey { get; set; }

    public bool IsConfigured() => TestProfileId > 0 && !string.IsNullOrWhiteSpace(EncryptedTestServerKey);
}
