using System.Net;
using CrippledToe.News.Sources;
using CrippledToe.News.Takes;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace CrippledToe.News;

public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers <see cref="INewsReader"/> with publisher RSS feeds, Google News and Hacker News as sources.
    /// Settings come from the "News" section when <paramref name="configuration"/> is given.
    /// </summary>
    public static IServiceCollection AddNewsReader(
        this IServiceCollection services,
        IConfiguration? configuration = null,
        Action<NewsReaderOptions>? configure = null)
    {
        var builder = services.AddOptions<NewsReaderOptions>();
        if (configuration is not null) builder.Bind(configuration.GetSection(NewsReaderOptions.SectionName));
        if (configure is not null) builder.Configure(configure);
        builder.PostConfigure(o => o.ApplyDefaults());

        services.AddHttpClient(FeedFetcher.ClientName, (sp, client) =>
            {
                var o = sp.GetRequiredService<IOptions<NewsReaderOptions>>().Value;
                client.Timeout = o.RequestTimeout;
                client.DefaultRequestHeaders.UserAgent.ParseAdd(o.UserAgent);
                client.DefaultRequestHeaders.Accept.ParseAdd("application/rss+xml, application/atom+xml, application/xml;q=0.9, text/xml;q=0.8, */*;q=0.5");
            })
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
            {
                AutomaticDecompression = DecompressionMethods.All,
            });

        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton<FeedFetcher>();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<INewsSource, RssFeedSource>());
        services.TryAddEnumerable(ServiceDescriptor.Singleton<INewsSource, GoogleNewsSource>());
        services.TryAddEnumerable(ServiceDescriptor.Singleton<INewsSource, HackerNewsSource>());
        services.TryAddSingleton<INewsReader, NewsReader>();
        return services;
    }

    /// <summary>
    /// Registers <see cref="ICoinNews"/>: the news reader plus an LLM take per coin, from the "Takes" section.
    /// The Anthropic key comes from <c>Anthropic:ApiKey</c> (user secrets) or ANTHROPIC_API_KEY.
    /// </summary>
    public static IServiceCollection AddCoinNews(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddNewsReader(configuration);
        services.AddOptions<TakeOptions>()
            .Bind(configuration.GetSection(TakeOptions.SectionName))
            .PostConfigure(o => o.ApiKey ??= configuration["Anthropic:ApiKey"] ?? configuration["ANTHROPIC_API_KEY"]);

        var source = configuration.GetSection(TakeOptions.SectionName).GetValue<TakeSource?>(nameof(TakeOptions.Source));
        if (source == TakeSource.Demo) services.TryAddSingleton<ICoinSummarizer, DemoCoinSummarizer>();
        else services.TryAddSingleton<ICoinSummarizer, ClaudeCoinSummarizer>();
        services.TryAddSingleton<ICoinNews, CoinNewsService>();
        return services;
    }
}
