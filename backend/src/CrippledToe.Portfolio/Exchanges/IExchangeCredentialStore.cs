namespace CrippledToe.Portfolio.Exchanges;

/// <summary>Keys the user entered in the app, kept by the backend. Never sent back to the app.</summary>
public interface IExchangeCredentialStore
{
    ExchangeCredentials? Find(string exchangeId);

    void Save(string exchangeId, ExchangeCredentials credentials);

    /// <summary>True when there was a stored key to remove.</summary>
    bool Delete(string exchangeId);
}
