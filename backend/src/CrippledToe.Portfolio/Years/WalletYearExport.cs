using CrippledToe.Portfolio.Exchanges;

namespace CrippledToe.Portfolio.Years;

/// <summary>
/// A year as an Excel workbook, with what the Dutch tax office asks for crypto: the value on 1 January and on
/// 31 December, and everything bought and sold in between.
/// </summary>
public static class WalletYearExport
{
    public const string MediaType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    private const int WideColumn = 34;
    private const int Column = 18;

    public static string FileName(int year) => $"crippled-toe-{year}.xlsx";

    /// <param name="zone">The time zone the trade times are written in.</param>
    public static byte[] ToWorkbook(WalletYear year, TimeZoneInfo zone) =>
        Workbook.Write([Summary(year, zone), Coins(year), Trades(year, zone), Wallet(year, zone)]);

    private static Sheet Summary(WalletYear year, TimeZoneInfo zone)
    {
        List<IReadOnlyList<Cell>> rows =
        [
            Headings($"Crypto in {year.Year}"),
            [],
            WalletLine("Wallet at the start", year.Start, zone),
            WalletLine("Wallet at the end", year.End, zone),
            [new("Bought (fees included)"), Euro(year.SpentEur)],
            [new("Sold (after fees)"), Euro(year.ReceivedEur)],
            [new("Fees, as far as listed"), Euro(year.FeesEur)],
            [],
        ];
        rows.AddRange(Notes(year).Select(note => (IReadOnlyList<Cell>)[new(note, CellStyle.Wrapped)]));
        return new Sheet("Summary", [2 * WideColumn, Column, WideColumn], rows);
    }

    private static IEnumerable<string> Notes(WalletYear year)
    {
        foreach (var warning in year.Warnings) yield return $"Incomplete: {warning}";
        if (year.Start?.Day != new DateOnly(year.Year, 1, 1))
        {
            yield return "The wallet on 1 January was not saved. Look up that value in the exchange's own year statement.";
        }
        if (year.End?.Day != new DateOnly(year.Year + 1, 1, 1))
        {
            yield return "The wallet at the very end of the year was not saved. Look up that value in the exchange's own year statement.";
        }
        if (HasCoinWithoutPrice(year.Start) || HasCoinWithoutPrice(year.End))
        {
            yield return "Coins without a euro price are not in the wallet value. They are listed on the Wallet sheet.";
        }
        yield return "The wallet value is the first reading of a day, close to midnight only when the backend runs all night.";
        yield return "Swaps between coins, staking rewards, deposits and withdrawals are not listed.";
        yield return "This is an overview from your own accounts, not tax advice. Check it against the statements of your exchanges.";
    }

    private static bool HasCoinWithoutPrice(WalletDay? day) => day?.Coins.Any(c => c.ValueEur is null) == true;

    private static Sheet Coins(WalletYear year) => new(
        "Per coin",
        [Column, Column, Column, Column, Column, Column],
        [
            Headings("Coin", "Bought", "Paid", "Average buy price", "Sold", "Received"),
            .. year.Coins.Select(c => (IReadOnlyList<Cell>)
                [new(c.Symbol), Amount(c.BoughtAmount), Euro(c.SpentEur), Price(c.AverageBuyPriceEur), Amount(c.SoldAmount), Euro(c.ReceivedEur)]),
        ]);

    private static Sheet Trades(WalletYear year, TimeZoneInfo zone) => new(
        "Trades",
        [Column, Column, Column, Column, Column, Column, Column],
        [
            Headings("Time", "Exchange", "Buy or sell", "Coin", "Amount", "Euros, fee included", "Fee"),
            .. year.Trades.Reverse().Select(t => (IReadOnlyList<Cell>)
                [Moment(t.At, zone), new(t.Exchange), new(t.Side == TradeSide.Buy ? "Buy" : "Sell"), new(t.Symbol), Amount(t.Amount), Euro(t.TotalEur), Euro(t.FeeEur)]),
        ]);

    private static Sheet Wallet(WalletYear year, TimeZoneInfo zone) => new(
        "Wallet",
        [Column, Column, Column, Column],
        [.. WalletRows("At the start", year.Start, zone), [], .. WalletRows("At the end", year.End, zone)]);

    private static IEnumerable<IReadOnlyList<Cell>> WalletRows(string title, WalletDay? day, TimeZoneInfo zone)
    {
        yield return Headings(title);
        if (day is null)
        {
            yield return [new("Not saved")];
            yield break;
        }
        yield return [new("Read at"), Moment(day.ReadAt, zone)];
        yield return Headings("Coin", "Amount", "Price", "Value");
        foreach (var coin in day.Coins) yield return [new(coin.Symbol), Amount(coin.Amount), Price(coin.PriceEur), Euro(coin.ValueEur)];
        yield return [new("Euro cash"), default, default, Euro(day.CashEur)];
        yield return [new("Total", CellStyle.Heading), default, default, Euro(day.TotalEur)];
    }

    private static IReadOnlyList<Cell> WalletLine(string label, WalletDay? day, TimeZoneInfo zone) => day is null
        ? [new(label), new("Not saved")]
        : [new(label), Euro(day.TotalEur), Moment(day.ReadAt, zone)];

    private static IReadOnlyList<Cell> Headings(params string[] titles) => [.. titles.Select(t => new Cell(t, CellStyle.Heading))];

    private static Cell Euro(decimal? value) => new(value, CellStyle.Euro);

    /// <summary>Small coins cost far less than a cent, so prices keep their decimals.</summary>
    private static Cell Price(decimal? value) => value >= 1 ? Euro(value) : Amount(value);

    private static Cell Amount(decimal? value) => new(value, CellStyle.Amount);

    private static Cell Moment(DateTimeOffset at, TimeZoneInfo zone) => new(TimeZoneInfo.ConvertTime(at, zone).DateTime, CellStyle.Moment);
}
