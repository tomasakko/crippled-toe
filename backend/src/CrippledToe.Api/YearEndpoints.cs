using CrippledToe.Portfolio.Exchanges;
using CrippledToe.Portfolio.Years;

namespace CrippledToe.Api;

/// <summary>What <c>GET /api/portfolio/years/{year}</c> returns. The wallet at both ends is only in the export.</summary>
internal sealed record YearView(
    int Year,
    decimal SpentEur,
    decimal ReceivedEur,
    decimal FeesEur,
    IReadOnlyList<CoinYear> Coins,
    IReadOnlyList<ExchangeTrade> Trades,
    IReadOnlyList<string> Warnings);

internal static class YearEndpoints
{
    public static IEndpointRouteBuilder MapYearEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/portfolio/years/{year:int}", async Task<IResult> (int year, IWalletYears years, CancellationToken ct) =>
            {
                if (!years.IsAvailable(year)) return UnknownYear();
                var found = await years.GetAsync(year, ct).ConfigureAwait(false);
                return Results.Ok(new YearView(
                    found.Year, found.SpentEur, found.ReceivedEur, found.FeesEur, found.Coins, found.Trades, found.Warnings));
            })
            .WithName("GetYear")
            .WithSummary("Every coin bought and sold for euros in a year, with totals per coin.");

        app.MapGet("/api/portfolio/years/{year:int}/export", async Task<IResult> (int year, IWalletYears years, TimeProvider clock, CancellationToken ct) =>
            {
                if (!years.IsAvailable(year)) return UnknownYear();
                var found = await years.GetAsync(year, ct).ConfigureAwait(false);
                return Results.File(
                    WalletYearExport.ToWorkbook(found, clock.LocalTimeZone), WalletYearExport.MediaType, WalletYearExport.FileName(year));
            })
            .WithName("ExportYear")
            .WithSummary("The year as an Excel workbook: wallet at the start and end, totals per coin and every trade.");
        return app;
    }

    private static IResult UnknownYear() =>
        Results.Problem("There is nothing to show for that year.", statusCode: StatusCodes.Status404NotFound);
}
