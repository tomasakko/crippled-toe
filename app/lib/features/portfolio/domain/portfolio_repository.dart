import 'holding.dart';
import 'price_history.dart';

/// Where holdings come from. The app asks the backend, which merges every
/// connected exchange (Bitvavo and Kraken; Coinbase and public wallet
/// addresses later), so new exchanges don't touch the app.
abstract interface class PortfolioRepository {
  /// Throws [BackendUnavailableException] when the backend can't be reached.
  Future<Portfolio> fetchPortfolio();

  /// Price charts for [symbols] over [range]. Coins without a euro market are
  /// left out. Throws [BackendUnavailableException] when the backend can't be reached.
  Future<PriceHistory> fetchPriceHistory(List<String> symbols, HistoryRange range);

  /// What the whole wallet was worth on every saved day, oldest first.
  Future<List<PricePoint>> fetchWalletHistory();

  /// Hands an API key to the backend, which checks it with the exchange and
  /// stores it encrypted. Throws [ExchangeConnectException] when it's refused.
  Future<void> connectExchange(
    String exchangeId, {
    required String apiKey,
    required String apiSecret,
  });

  /// Makes the backend forget the key entered in the app. Throws [ExchangeConnectException] when it can't.
  Future<void> disconnectExchange(String exchangeId);
}

/// The backend didn't accept a key. [message] says why, for the user.
class ExchangeConnectException implements Exception {
  const ExchangeConnectException(this.message);

  final String message;

  @override
  String toString() => message;
}
