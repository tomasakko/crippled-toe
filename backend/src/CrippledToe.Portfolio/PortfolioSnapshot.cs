namespace CrippledToe.Portfolio;

/// <summary>Everything the portfolio screen shows, in euros. What <c>GET /api/portfolio</c> returns.</summary>
/// <param name="TotalEur">Coins (with a price) plus euro cash.</param>
/// <param name="CashEur">Euros sitting in the accounts, not invested.</param>
/// <param name="Holdings">Coins held, biggest value first; coins without a euro price last.</param>
/// <param name="Exchanges">One entry per source, connected or not, so the app can tell "empty" from "not set up".</param>
/// <param name="Warnings">Partial problems the user should know about, e.g. prices missing.</param>
public sealed record PortfolioSnapshot(
    string Currency,
    DateTimeOffset UpdatedAt,
    decimal TotalEur,
    decimal CashEur,
    IReadOnlyList<HoldingDto> Holdings,
    IReadOnlyList<ExchangeStatusDto> Exchanges,
    IReadOnlyList<string> Warnings);

/// <summary>One coin across all sources.</summary>
/// <param name="PriceEur">Null when the coin has no euro market; then the value is unknown too.</param>
public sealed record HoldingDto(
    string Symbol,
    string Name,
    decimal Amount,
    decimal Available,
    decimal InOrder,
    decimal Staked,
    decimal? PriceEur,
    decimal? ValueEur,
    decimal? Change1DPercent,
    decimal? Change1WPercent,
    decimal? Change1YPercent,
    IReadOnlyList<string> Sources);

public enum ExchangeState
{
    /// <summary>No key set up yet.</summary>
    NotConfigured,

    /// <summary>Balances were read just now.</summary>
    Connected,

    /// <summary>Set up, but this refresh failed; see the message.</summary>
    Error,
}

/// <param name="SyncedAt">When balances were last read successfully (this refresh), or null.</param>
/// <param name="Message">What went wrong, safe to show to the user. Null unless <see cref="State"/> is Error.</param>
public sealed record ExchangeStatusDto(string Id, string Name, ExchangeState State, DateTimeOffset? SyncedAt, string? Message);
