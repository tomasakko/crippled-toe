using CrippledToe.Portfolio.Exchanges;
using CrippledToe.Portfolio.Wallets;

namespace CrippledToe.Api;

/// <summary>Body of <c>POST /api/wallets</c>.</summary>
internal sealed record NewWalletAddress(string? Address, string? Name);

internal static class WalletEndpoints
{
    public static IEndpointRouteBuilder MapWalletEndpoints(this IEndpointRouteBuilder app)
    {
        var wallets = app.MapGroup("/api/wallets");

        wallets.MapGet("", (IWalletAddresses addresses, CancellationToken ct) => addresses.ListAsync(ct))
            .WithName("ListWalletAddresses")
            .WithSummary("The public addresses that count towards the portfolio, with the coins on each.");

        wallets.MapPost("", async (NewWalletAddress body, IWalletAddresses addresses, CancellationToken ct) =>
            {
                try
                {
                    var added = await addresses.AddAsync(body.Address, body.Name, ct).ConfigureAwait(false);
                    return Results.Created($"/api/wallets/{added.Id}", added);
                }
                catch (ExchangeException ex)
                {
                    return ExchangeEndpoints.ToProblem(ex);
                }
            })
            .RequireRateLimiting(ApiSecurity.CredentialsPolicy)
            .WithName("AddWalletAddress")
            .WithSummary("Adds a public Bitcoin, Ethereum or Kaspa address after reading its balance once.");

        wallets.MapDelete("/{id:guid}", (Guid id, IWalletAddresses addresses) =>
                addresses.Remove(id) ? Results.NoContent() : Results.NotFound())
            .WithName("RemoveWalletAddress");

        return app;
    }
}
