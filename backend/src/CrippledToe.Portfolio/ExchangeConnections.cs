using CrippledToe.Portfolio.Exchanges;

namespace CrippledToe.Portfolio;

/// <summary>Connects and disconnects exchanges with keys the user enters in the app.</summary>
public interface IExchangeConnections
{
    bool Exists(string exchangeId);

    /// <summary>
    /// Checks the key with the exchange, then stores it encrypted. A rejected key is not stored and
    /// throws <see cref="ExchangeException"/> with a message for the user.
    /// </summary>
    Task ConnectAsync(string exchangeId, ExchangeCredentials credentials, CancellationToken ct);

    /// <summary>Removes the key entered in the app. A key from configuration stays in use.</summary>
    bool Disconnect(string exchangeId);
}

internal sealed class ExchangeConnections(IEnumerable<IExchangeConnector> connectors, IExchangeCredentialStore store) : IExchangeConnections
{
    public bool Exists(string exchangeId) => Find(exchangeId) is not null;

    public async Task ConnectAsync(string exchangeId, ExchangeCredentials credentials, CancellationToken ct)
    {
        var connector = Find(exchangeId) ?? throw new ArgumentException($"Unknown exchange '{exchangeId}'.", nameof(exchangeId));
        await connector.VerifyCredentialsAsync(credentials, ct).ConfigureAwait(false);
        store.Save(connector.Id, credentials);
    }

    public bool Disconnect(string exchangeId) => Find(exchangeId) is { } connector && store.Delete(connector.Id);

    private IKeyedExchangeConnector? Find(string exchangeId) =>
        connectors.OfType<IKeyedExchangeConnector>().FirstOrDefault(c => string.Equals(c.Id, exchangeId, StringComparison.OrdinalIgnoreCase));
}
