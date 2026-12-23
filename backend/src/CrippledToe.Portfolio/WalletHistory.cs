using CrippledToe.Core.Storage;

namespace CrippledToe.Portfolio;

/// <summary>The whole wallet as it was first read on a day (backend's local time): close to midnight when it runs all night.</summary>
/// <param name="Sources">The exchanges counted, so a jump from connecting one more can be explained.</param>
public sealed record WalletDay(
    DateOnly Day,
    DateTimeOffset ReadAt,
    decimal TotalEur,
    decimal CashEur,
    IReadOnlyList<WalletDayCoin> Coins,
    IReadOnlyList<string> Sources);

/// <param name="PriceEur">Null when the coin has no euro market; it is not in the total either.</param>
public sealed record WalletDayCoin(string Symbol, decimal Amount, decimal? PriceEur, decimal? ValueEur);

/// <summary>What the wallet was worth, one entry per day, oldest first.</summary>
public interface IWalletHistory
{
    IReadOnlyList<WalletDay> All();

    bool Has(DateOnly day);

    /// <summary>Saves the day unless it is there already, so the first reading stays.</summary>
    void Add(WalletDay day);
}

internal sealed class WalletHistory(IValueStore store) : IWalletHistory
{
    public const string StoreName = "wallet-history";

    private readonly IStoredValue<List<WalletDay>> _days = store.Open<List<WalletDay>>(StoreName, () => []);

    public IReadOnlyList<WalletDay> All() => _days.Read();

    public bool Has(DateOnly day) => _days.Read().Exists(d => d.Day == day);

    public void Add(WalletDay day)
    {
        if (!Has(day.Day)) _days.Update(all => [.. all, day]);
    }
}
