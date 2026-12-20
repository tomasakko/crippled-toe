namespace CrippledToe.Alerts;

public enum AlertDirection
{
    Above,
    Below,
}

/// <summary>
/// "Tell me when <see cref="Symbol"/> goes above/below <see cref="TargetEur"/>". Fires once, then switches itself
/// off and keeps when and at what price it fired; switching it on again re-arms it.
/// </summary>
public sealed record PriceAlert(
    Guid Id,
    string Symbol,
    AlertDirection Direction,
    decimal TargetEur,
    bool Enabled,
    DateTimeOffset CreatedAt,
    DateTimeOffset? TriggeredAt = null,
    decimal? TriggeredPriceEur = null)
{
    public bool IsMetBy(decimal priceEur) => Direction == AlertDirection.Above ? priceEur >= TargetEur : priceEur <= TargetEur;
}

/// <summary>What the app sends to create an alert.</summary>
public sealed record NewPriceAlert(string Symbol, AlertDirection Direction, decimal TargetEur);

/// <summary>What the app sends to switch an alert on or off.</summary>
public sealed record AlertSwitch(bool Enabled);

/// <summary>The request can't be done; <see cref="Exception.Message"/> says why, for the user.</summary>
public sealed class AlertRequestException(string message) : Exception(message);
