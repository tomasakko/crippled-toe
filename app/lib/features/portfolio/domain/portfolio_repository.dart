import 'holding.dart';

/// Where holdings come from. The app asks the backend, which merges every
/// connected exchange (Bitvavo now; Kraken, Coinbase and public wallet
/// addresses after the MVP), so new exchanges don't touch the app.
abstract interface class PortfolioRepository {
  /// Throws [PortfolioUnavailableException] when the backend can't be reached.
  Future<Portfolio> fetchPortfolio();

  /// Hands an API key to the backend, which checks it with the exchange and
  /// stores it encrypted. Throws [ExchangeConnectException] when it's refused.
  Future<void> connectExchange(
    String exchangeId, {
    required String apiKey,
    required String apiSecret,
  });
}

/// The backend didn't accept a key. [message] says why, for the user.
class ExchangeConnectException implements Exception {
  const ExchangeConnectException(this.message);

  final String message;

  @override
  String toString() => message;
}

/// The portfolio couldn't be loaded at all (backend down, bad answer).
/// Problems with one exchange come back inside [Portfolio.exchanges] instead.
class PortfolioUnavailableException implements Exception {
  const PortfolioUnavailableException(this.message, {this.hint});

  /// What went wrong, for the user.
  final String message;

  /// What to try, e.g. how to start the backend.
  final String? hint;

  @override
  String toString() => message;
}
