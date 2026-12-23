using CrippledToe.Alerts.Push;
using CrippledToe.Core;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace CrippledToe.Alerts;

public static class ServiceCollectionExtensions
{
    private static readonly TimeSpan PushTimeout = TimeSpan.FromSeconds(15);

    /// <summary>
    /// Registers price alerts (kept by <c>AddStorage</c>), the monitor that fires them on live
    /// prices and push through FCM (<c>Push:Fcm</c>) and web push. Needs <c>AddPortfolio</c> and <c>AddLivePrices</c>.
    /// </summary>
    public static IServiceCollection AddPriceAlerts(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddStorage(configuration);
        services.AddOptions<AlertOptions>()
            .Bind(configuration.GetSection(AlertOptions.SectionName))
            .Validate(o => o.CheckInterval >= TimeSpan.FromSeconds(1), "Alerts:CheckInterval must be at least one second.");
        services.AddOptions<FcmOptions>().Bind(configuration.GetSection(FcmOptions.SectionName));
        services.AddOptions<WebPushOptions>().Configure(o => o.Sender = FindSender(configuration["AllowedHosts"]) ?? o.Sender);
        services.AddHttpClient(FcmPushSender.ClientName, c => c.Timeout = PushTimeout);
        // No request logs: whoever knows a web app's push address can reach it.
        services.AddHttpClient(WebPushSender.ClientName, c => c.Timeout = PushTimeout).RemoveAllLoggers();

        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton<IAlertService, AlertService>();
        services.TryAddSingleton<IDeviceRegistry, DeviceRegistry>();
        services.TryAddSingleton<IWebPushKeys, WebPushKeys>();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IPushSender, FcmPushSender>());
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IPushSender, WebPushSender>());
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IAlertNotifier, PushAlertNotifier>());
        services.AddHostedService<AlertMonitor>();
        return services;
    }

    /// <summary>The backend's public address: the first host it answers to that isn't this machine itself.</summary>
    internal static string? FindSender(string? allowedHosts) =>
        (allowedHosts ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(host => Uri.CheckHostName(host) == UriHostNameType.Dns && host != "localhost")
            .Select(host => $"https://{host}")
            .FirstOrDefault();
}
