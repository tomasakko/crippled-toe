import 'holding.dart';

/// Where holdings come from. Phase 3 adds a Bitvavo implementation behind
/// this interface (via the backend); Kraken, Coinbase and public wallet
/// addresses follow after the MVP without touching the presentation layer.
abstract interface class PortfolioRepository {
  Future<Portfolio> fetchPortfolio();
}
