using CrippledToe.Alerts.Push;
using CrippledToe.Core;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace CrippledToe.Alerts;

public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers price alerts (stored under <c>Storage:DataDirectory</c>), the monitor that fires them on live
    /// prices and push through FCM (<c>Push:Fcm</c>). Needs <c>AddPortfolio</c> and <c>AddLivePrices</c>.
    /// </summary>
    public static IServiceCollection AddPriceAlerts(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<StorageOptions>().Bind(configuration.GetSection(StorageOptions.SectionName));
        services.AddOptions<AlertOptions>()
            .Bind(configuration.GetSection(AlertOptions.SectionName))
            .Validate(o => o.CheckInterval >= TimeSpan.FromSeconds(1), "Alerts:CheckInterval must be at least one second.");
        services.AddOptions<FcmOptions>().Bind(configuration.GetSection(FcmOptions.SectionName));
        services.AddHttpClient(FcmPushSender.ClientName, c => c.Timeout = TimeSpan.FromSeconds(15));

        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton<IAlertService, AlertService>();
        services.TryAddSingleton<IDeviceRegistry, DeviceRegistry>();
        services.TryAddSingleton<IPushSender, FcmPushSender>();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IAlertNotifier, PushAlertNotifier>());
        services.AddHostedService<AlertMonitor>();
        return services;
    }
}
