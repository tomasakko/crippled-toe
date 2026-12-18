import '../domain/holding.dart';
import '../domain/portfolio_repository.dart';

/// Fixed demo holdings until the Bitvavo connection lands in phase 3.
class SamplePortfolioRepository implements PortfolioRepository {
  const SamplePortfolioRepository();

  static const holdings = [
    Holding(symbol: 'BTC', name: 'Bitcoin', amount: 0.0021, priceEur: 82400, change24hPercent: 1.8),
    Holding(symbol: 'ETH', name: 'Ethereum', amount: 0.045, priceEur: 2950, change24hPercent: -2.4),
    Holding(symbol: 'SOL', name: 'Solana', amount: 0.6, priceEur: 128, change24hPercent: 4.1),
    Holding(symbol: 'ADA', name: 'Cardano', amount: 85, priceEur: 0.52, change24hPercent: -0.7),
    Holding(symbol: 'XRP', name: 'XRP', amount: 30, priceEur: 1.9, change24hPercent: 0.3),
  ];

  @override
  Future<Portfolio> fetchPortfolio() async => const Portfolio(holdings);
}
