using CrippledToe.Portfolio.Bitvavo;
using CrippledToe.Portfolio.Exchanges;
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

        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton<BitvavoClient>();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IExchangeConnector, BitvavoConnector>());
        services.TryAddSingleton<IPriceSource, BitvavoPriceSource>();
        services.TryAddSingleton<IPortfolioService, PortfolioService>();
        return services;
    }
}
