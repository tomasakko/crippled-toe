using CrippledToe.Core;
using CrippledToe.Portfolio.Bitvavo;
using CrippledToe.Portfolio.Demo;
using CrippledToe.Portfolio.Exchanges;
using CrippledToe.Portfolio.Live;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace CrippledToe.Portfolio;

public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers <see cref="IPortfolioService"/> with Bitvavo as the first exchange and Bitvavo's public
    /// market data as the price source. Settings come from <c>Exchanges:Bitvavo</c>.
    /// Keys entered in the app are stored encrypted with ASP.NET Core Data Protection under <c>Exchanges:DataDirectory</c>.
    /// Later exchanges register one more <see cref="IExchangeConnector"/> here.
    /// </summary>
    public static IServiceCollection AddPortfolio(
        this IServiceCollection services,
        IConfiguration? configuration = null,
        Action<BitvavoOptions>? configureBitvavo = null)
    {
        var bitvavo = services.AddOptions<BitvavoOptions>();
        if (configuration is not null) bitvavo.Bind(configuration.GetSection(BitvavoOptions.SectionName));
        if (configureBitvavo is not null) bitvavo.Configure(configureBitvavo);
        bitvavo.Validate(o => o.AccessWindowMs is > 0 and <= 60_000, "Exchanges:Bitvavo:AccessWindowMs must be between 1 and 60000.");

        services.AddHttpClient(BitvavoClient.ClientName, (sp, client) =>
        {
            var o = sp.GetRequiredService<IOptions<BitvavoOptions>>().Value;
            client.Timeout = o.RequestTimeout;
            client.DefaultRequestHeaders.UserAgent.ParseAdd("CrippledToe/0.1");
        });

        var store = services.AddOptions<CredentialStoreOptions>();
        if (configuration is not null) store.Bind(configuration.GetSection(CredentialStoreOptions.SectionName));
        services.AddDataProtection();

        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton<IExchangeCredentialStore, ProtectedFileCredentialStore>();
        services.TryAddSingleton<IExchangeConnections, ExchangeConnections>();
        services.TryAddSingleton<BitvavoClient>();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IExchangeConnector, BitvavoConnector>());
        services.TryAddSingleton<BitvavoPriceSource>();
        services.TryAddSingleton<IPriceSource>(sp => sp.GetRequiredService<BitvavoPriceSource>());
        services.TryAddSingleton<IPriceHistory>(sp => sp.GetRequiredService<BitvavoPriceSource>());
        services.TryAddSingleton<IPortfolioService, PortfolioService>();
        if (configuration?.GetValue<bool>(DemoWalletConnector.EnabledSetting) == true)
        {
            services.TryAddEnumerable(ServiceDescriptor.Singleton<IExchangeConnector, DemoWalletConnector>());
        }
        return services;
    }

    /// <summary>Registers <see cref="IWalletHistory"/> and the job that saves the wallet every day. Needs <see cref="AddPortfolio"/>.</summary>
    public static IServiceCollection AddWalletHistory(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddStorage(configuration);
        services.TryAddSingleton<IWalletHistory, WalletHistory>();
        services.AddHostedService<WalletRecorder>();
        return services;
    }

    /// <summary>
    /// Registers <see cref="ILivePrices"/>: a hosted service that streams prices for watched coins from Bitvavo's
    /// public WebSocket, or a simulation when <c>LivePrices:Source</c> is <c>Simulated</c>. Needs <see cref="AddPortfolio"/>.
    /// </summary>
    public static IServiceCollection AddLivePrices(
        this IServiceCollection services,
        IConfiguration? configuration = null,
        Action<LivePriceOptions>? configure = null)
    {
        var live = services.AddOptions<LivePriceOptions>();
        if (configuration is not null) live.Bind(configuration.GetSection(LivePriceOptions.SectionName));
        if (configure is not null) live.Configure(configure);
        live.Validate(o => o.MaxSymbolsPerWatcher is > 0 and <= 200, "LivePrices:MaxSymbolsPerWatcher must be between 1 and 200.");

        services.TryAddSingleton<ITickerFeed>(sp => sp.GetRequiredService<IOptions<LivePriceOptions>>().Value.Source switch
        {
            LivePriceSource.Simulated => ActivatorUtilities.CreateInstance<SimulatedTickerFeed>(sp),
            _ => ActivatorUtilities.CreateInstance<BitvavoTickerFeed>(sp),
        });
        services.TryAddSingleton<LivePriceService>();
        services.TryAddSingleton<ILivePrices>(sp => sp.GetRequiredService<LivePriceService>());
        services.AddHostedService(sp => sp.GetRequiredService<LivePriceService>());
        return services;
    }
}
