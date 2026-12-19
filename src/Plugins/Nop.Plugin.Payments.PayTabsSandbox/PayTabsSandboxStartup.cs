using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Nop.Core.Infrastructure;

namespace Nop.Plugin.Payments.PayTabsSandbox;

public sealed class PayTabsSandboxStartup : INopStartup
{
    public int Order => 3000;

    public void ConfigureServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddHttpClient<PayTabsSandboxGateway>(client =>
        {
            client.BaseAddress = new Uri($"https://{PayTabsSandboxGateway.Host}/");
            client.Timeout = TimeSpan.FromSeconds(20);
        }).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
    }

    public void Configure(IApplicationBuilder application) { }
}
