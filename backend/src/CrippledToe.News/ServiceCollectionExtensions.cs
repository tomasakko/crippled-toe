using System.Net;
using CrippledToe.News.Sources;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace CrippledToe.News;

public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers <see cref="INewsReader"/> with publisher RSS feeds and Google News as sources.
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
        services.TryAddSingleton<INewsReader, NewsReader>();
        return services;
    }
}
