using CrippledToe.Core;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace CrippledToe.Picks;

public static class ServiceCollectionExtensions
{
    /// <summary>Registers money rules, picks and the pick log. Needs <c>AddPortfolio</c> and <c>AddCoinNews</c>.</summary>
    public static IServiceCollection AddPicks(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<StorageOptions>().Bind(configuration.GetSection(StorageOptions.SectionName));
        services.AddOptions<RecommendationsOptions>().Bind(configuration.GetSection(RecommendationsOptions.SectionName));
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton<IRulesStore, RulesStore>();
        services.TryAddSingleton<IPickLog, PickLog>();
        services.TryAddSingleton<IPicksService, PicksService>();
        return services;
    }
}
