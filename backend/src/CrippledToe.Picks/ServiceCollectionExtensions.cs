using CrippledToe.Core;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace CrippledToe.Picks;

public static class ServiceCollectionExtensions
{
    /// <summary>Registers money rules, picks, the pick log and the background news refresh. Needs <c>AddPortfolio</c> and <c>AddCoinNews</c>.</summary>
    public static IServiceCollection AddPicks(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddStorage(configuration);
        services.AddOptions<RecommendationsOptions>().Bind(configuration.GetSection(RecommendationsOptions.SectionName));
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton<IRulesStore, RulesStore>();
        services.TryAddSingleton<IPickLog, PickLog>();
        services.TryAddSingleton<IPicksService, PicksService>();
        services.AddOptions<NewsRefreshOptions>()
            .Bind(configuration.GetSection(NewsRefreshOptions.SectionName))
            .Validate(o => o.Interval >= TimeSpan.FromMinutes(1), "NewsRefresh:Interval must be at least a minute.")
            .Validate(o => o.FirstRunAfter >= TimeSpan.Zero, "NewsRefresh:FirstRunAfter can't be negative.");
        services.AddHostedService<NewsRefresher>();
        return services;
    }
}
