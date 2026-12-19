using CrippledToe.News;
using CrippledToe.News.Takes;

namespace CrippledToe.Api;

internal static class NewsEndpoints
{
    public static IEndpointRouteBuilder MapNewsEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/news/{symbol}", async Task<IResult> (string symbol, ICoinNews news, CancellationToken ct) =>
            {
                if (!KnownCoins.IsTicker(symbol))
                {
                    return Results.Problem($"'{symbol}' is not a coin ticker.", statusCode: StatusCodes.Status400BadRequest);
                }
                return Results.Ok(await news.GetAsync(symbol, ct).ConfigureAwait(false));
            })
            .RequireRateLimiting(ApiSecurity.NewsPolicy)
            .WithName("GetCoinNews")
            .WithSummary("Recent articles about one coin, newest first, with an LLM take (summary, sentiment, where sources disagree).");
        return app;
    }
}
