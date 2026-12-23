namespace CrippledToe.Portfolio.Exchanges;

/// <summary>
/// One place where the user keeps coins: an exchange account (Bitvavo, Kraken, Coinbase)
/// or public wallet addresses. Adding a source means one new implementation of this
/// interface; the portfolio service, the API and the app stay as they are.
/// </summary>
public interface IExchangeConnector
{
    /// <summary>Stable lower-case id, e.g. <c>bitvavo</c>. Sent to the app.</summary>
    string Id { get; }

    /// <summary>Name for the UI, e.g. <c>Bitvavo</c>.</summary>
    string DisplayName { get; }

    /// <summary>False when the user has not set up a key (or address) for this source yet.</summary>
    bool IsConfigured { get; }

    /// <summary>
    /// Everything held at this source, one entry per asset, fiat cash included (symbol <c>EUR</c>).
    /// Throws <see cref="ExchangeException"/> when the source refuses or can't be reached.
    /// </summary>
    Task<IReadOnlyList<ExchangeBalance>> GetBalancesAsync(CancellationToken ct);

    /// <summary>
    /// Coins bought and sold for euros from <paramref name="from"/> up to <paramref name="until"/> (now when null); a few just
    /// outside may come along. Swaps between coins are left out, and sources without a trade history return none.
    /// Throws <see cref="ExchangeException"/> like <see cref="GetBalancesAsync"/>.
    /// </summary>
    Task<ExchangeTrades> GetTradesAsync(DateTimeOffset from, DateTimeOffset? until, CancellationToken ct) =>
        Task.FromResult(ExchangeTrades.None);
}

/// <summary>A source that needs an API key from the user.</summary>
public interface IKeyedExchangeConnector : IExchangeConnector
{
    /// <summary>Checks that the source accepts <paramref name="credentials"/>; throws <see cref="ExchangeException"/> when not.</summary>
    Task VerifyCredentialsAsync(ExchangeCredentials credentials, CancellationToken ct);
}
