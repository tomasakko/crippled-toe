using CrippledToe.Core;
using CrippledToe.Portfolio.Bitvavo;
using CrippledToe.Portfolio.Coinbase;
using CrippledToe.Portfolio.Demo;
using CrippledToe.Portfolio.Exchanges;
using CrippledToe.Portfolio.Kraken;
using CrippledToe.Portfolio.Live;
using CrippledToe.Portfolio.Wallets;
using CrippledToe.Portfolio.Years;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace CrippledToe.Portfolio;

public static class ServiceCollectionExtensions
{
    private static readonly TimeSpan WalletRequestTimeout = TimeSpan.FromSeconds(10);

    /// <summary>A balance is a few hundred bytes; anything far bigger is not an answer.</summary>
    private const int MaxWalletAnswerBytes = 64 * 1024;

    /// <summary>
    /// Registers <see cref="IPortfolioService"/> with Bitvavo, Kraken and Coinbase, and the public market data
    /// of the first two as the price source. Settings come from <c>Exchanges:Bitvavo</c>, <c>Exchanges:Kraken</c> and <c>Exchanges:Coinbase</c>.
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
            client.DefaultRequestHeaders.UserAgent.ParseAdd(ExchangeHttp.UserAgent);
        }).RefuseRedirects();

        var kraken = services.AddOptions<KrakenOptions>();
        if (configuration is not null) kraken.Bind(configuration.GetSection(KrakenOptions.SectionName));
        services.AddHttpClient(KrakenClient.ClientName, (sp, client) =>
        {
            client.Timeout = sp.GetRequiredService<IOptions<KrakenOptions>>().Value.RequestTimeout;
            client.DefaultRequestHeaders.UserAgent.ParseAdd(ExchangeHttp.UserAgent);
        }).RefuseRedirects();

        var coinbase = services.AddOptions<CoinbaseOptions>();
        if (configuration is not null) coinbase.Bind(configuration.GetSection(CoinbaseOptions.SectionName));
        services.AddHttpClient(CoinbaseClient.ClientName, (sp, client) =>
        {
            client.Timeout = sp.GetRequiredService<IOptions<CoinbaseOptions>>().Value.RequestTimeout;
            client.DefaultRequestHeaders.UserAgent.ParseAdd(ExchangeHttp.UserAgent);
        }).RefuseRedirects();

        var store = services.AddOptions<CredentialStoreOptions>();
        if (configuration is not null) store.Bind(configuration.GetSection(CredentialStoreOptions.SectionName));
        services.AddDataProtection();

        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton<IExchangeCredentialStore, ProtectedFileCredentialStore>();
        services.TryAddSingleton<IExchangeConnections, ExchangeConnections>();
        services.TryAddSingleton<BitvavoClient>();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IExchangeConnector, BitvavoConnector>());
        services.TryAddSingleton<KrakenClient>();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IExchangeConnector, KrakenConnector>());
        services.TryAddSingleton<CoinbaseClient>();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IExchangeConnector, CoinbaseConnector>());
        services.TryAddSingleton<BitvavoPriceSource>();
        services.TryAddSingleton<KrakenPriceSource>();
        services.TryAddSingleton<ExchangePrices>();
        services.TryAddSingleton<IPriceSource>(sp => sp.GetRequiredService<ExchangePrices>());
        services.TryAddSingleton<IPriceHistory>(sp => sp.GetRequiredService<ExchangePrices>());
        services.TryAddSingleton<IPortfolioService, PortfolioService>();
        if (configuration?.GetValue<bool>(DemoWalletConnector.EnabledSetting) == true)
        {
            services.TryAddEnumerable(ServiceDescriptor.Singleton<IExchangeConnector, DemoWalletConnector>());
        }
        return services;
    }

    /// <summary>A redirect would take the headers with the user's key along to another address.</summary>
    private static IHttpClientBuilder RefuseRedirects(this IHttpClientBuilder client) =>
        client.UseSocketsHttpHandler((handler, _) => handler.AllowAutoRedirect = false);

    /// <summary>Adds the user's public Bitcoin, Ethereum and Kaspa addresses to the portfolio. Needs <see cref="AddPortfolio"/>.</summary>
    public static IServiceCollection AddWalletAddresses(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddStorage(configuration);
        services.AddHttpClient(WalletNetwork.ClientName, client =>
            {
                client.Timeout = WalletRequestTimeout;
                client.MaxResponseContentBufferSize = MaxWalletAnswerBytes;
                client.DefaultRequestHeaders.UserAgent.ParseAdd(ExchangeHttp.UserAgent);
            })
            // The default loggers write every web address, and here those hold the user's wallet addresses.
            .RemoveAllLoggers();

        services.TryAddSingleton<WalletAddresses>();
        services.TryAddSingleton<IWalletAddresses>(sp => sp.GetRequiredService<WalletAddresses>());
        return services.AddWalletNetwork<BitcoinNetwork>().AddWalletNetwork<EthereumNetwork>().AddWalletNetwork<KaspaNetwork>();
    }

    private static IServiceCollection AddWalletNetwork<TNetwork>(this IServiceCollection services)
        where TNetwork : WalletNetwork
    {
        services.AddSingleton<TNetwork>();
        services.AddSingleton<WalletNetwork>(sp => sp.GetRequiredService<TNetwork>());
        return services.AddSingleton<IExchangeConnector>(sp =>
            new WalletConnector(sp.GetRequiredService<TNetwork>(), sp.GetRequiredService<WalletAddresses>()));
    }

    /// <summary>Registers <see cref="IWalletHistory"/>, the job that saves the wallet every day, and <see cref="IWalletYears"/>. Needs <see cref="AddPortfolio"/>.</summary>
    public static IServiceCollection AddWalletHistory(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddStorage(configuration);
        services.TryAddSingleton<IWalletHistory, WalletHistory>();
        services.TryAddSingleton<IWalletYears, WalletYears>();
        services.AddHostedService<WalletRecorder>();
        return services;
    }

    /// <summary>
    /// Registers <see cref="ILivePrices"/>: a hosted service that streams prices for watched coins from the
    /// exchanges' public WebSockets, or a simulation when <c>LivePrices:Source</c> is <c>Simulated</c>. Needs <see cref="AddPortfolio"/>.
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

        services.TryAddSingleton<BitvavoTickerFeed>();
        services.TryAddSingleton<KrakenTickerFeed>();
        services.TryAddSingleton<ITickerFeed>(sp => sp.GetRequiredService<IOptions<LivePriceOptions>>().Value.Source switch
        {
            LivePriceSource.Simulated => ActivatorUtilities.CreateInstance<SimulatedTickerFeed>(sp),
            _ => ActivatorUtilities.CreateInstance<ExchangeTickerFeed>(sp),
        });
        services.TryAddSingleton<LivePriceService>();
        services.TryAddSingleton<ILivePrices>(sp => sp.GetRequiredService<LivePriceService>());
        services.AddHostedService(sp => sp.GetRequiredService<LivePriceService>());
        return services;
    }
}
