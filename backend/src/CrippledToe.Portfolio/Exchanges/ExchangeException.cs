namespace CrippledToe.Portfolio.Exchanges;

/// <summary>Why a source could not deliver balances or prices.</summary>
public enum ExchangeErrorKind
{
    /// <summary>The key was rejected: wrong key or secret, missing View permission, or an IP not on the whitelist.</summary>
    Unauthorized,

    /// <summary>Too many requests; try again in a minute.</summary>
    RateLimited,

    /// <summary>The source could not be reached or answered with a server error.</summary>
    Unavailable,

    /// <summary>The source answered with something we could not read.</summary>
    BadResponse,

    /// <summary>A wallet address that doesn't exist, is there already or isn't supported.</summary>
    InvalidAddress,
}

/// <summary>A failure talking to an exchange. <see cref="Exception.Message"/> is safe to show to the user.</summary>
public sealed class ExchangeException : Exception
{
    public ExchangeException()
    {
    }

    public ExchangeException(string message) : base(message)
    {
    }

    public ExchangeException(string message, Exception innerException) : base(message, innerException)
    {
    }

    public ExchangeException(ExchangeErrorKind kind, string message, Exception? innerException = null)
        : base(message, innerException)
    {
        Kind = kind;
    }

    public ExchangeErrorKind Kind { get; } = ExchangeErrorKind.Unavailable;
}
