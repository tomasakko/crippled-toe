using CrippledToe.Portfolio;
using CrippledToe.Portfolio.Exchanges;

namespace CrippledToe.Api;

/// <summary>Body of <c>PUT /api/exchanges/{id}/credentials</c>.</summary>
internal sealed record CredentialsRequest(string? ApiKey, string? ApiSecret);

internal static class ExchangeEndpoints
{
    public static IEndpointRouteBuilder MapExchangeEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/exchanges/{exchangeId}/credentials").RequireRateLimiting(ApiSecurity.CredentialsPolicy);

        group.MapPut("", async (string exchangeId, CredentialsRequest body, IExchangeConnections connections, CancellationToken ct) =>
            {
                if (!connections.Exists(exchangeId)) return UnknownExchange(exchangeId);

                var apiKey = body.ApiKey?.Trim();
                var apiSecret = body.ApiSecret?.Trim();
                if (ExchangeCredentials.Problem(apiKey, apiSecret) is { } problem)
                {
                    return Results.Problem(problem, statusCode: StatusCodes.Status400BadRequest);
                }

                try
                {
                    await connections.ConnectAsync(exchangeId, new ExchangeCredentials(apiKey!, apiSecret!), ct).ConfigureAwait(false);
                    return Results.NoContent();
                }
                catch (ExchangeException ex)
                {
                    return ToProblem(ex);
                }
            })
            .WithName("ConnectExchange")
            .WithSummary("Checks an API key with the exchange and, if it works, stores it encrypted. The key is never returned.");

        group.MapDelete("", (string exchangeId, IExchangeConnections connections) =>
            {
                if (!connections.Exists(exchangeId)) return UnknownExchange(exchangeId);
                connections.Disconnect(exchangeId);
                return Results.NoContent();
            })
            .WithName("DisconnectExchange")
            .WithSummary("Forgets the API key entered in the app.");

        return app;
    }

    internal static IResult ToProblem(ExchangeException ex) => Results.Problem(ex.Message, statusCode: ex.Kind switch
    {
        ExchangeErrorKind.Unauthorized or ExchangeErrorKind.InvalidAddress => StatusCodes.Status422UnprocessableEntity,
        ExchangeErrorKind.RateLimited => StatusCodes.Status429TooManyRequests,
        _ => StatusCodes.Status502BadGateway,
    });

    private static IResult UnknownExchange(string exchangeId) =>
        Results.Problem($"Unknown exchange '{exchangeId}'.", statusCode: StatusCodes.Status404NotFound);
}
