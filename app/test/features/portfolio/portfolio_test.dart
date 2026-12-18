import 'package:crippled_toe/features/portfolio/domain/holding.dart';
import 'package:crippled_toe/features/portfolio/domain/portfolio_repository.dart';
import 'package:crippled_toe/features/portfolio/presentation/portfolio_providers.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';

class _FakeRepository implements PortfolioRepository {
  _FakeRepository(this.portfolio);

  final Portfolio portfolio;

  @override
  Future<Portfolio> fetchPortfolio() async => portfolio;
}

void main() {
  const btc = Holding(
    symbol: 'BTC',
    name: 'Bitcoin',
    amount: 0.5,
    priceEur: 80000,
    change24hPercent: 1,
  );
  const eth = Holding(
    symbol: 'ETH',
    name: 'Ethereum',
    amount: 2,
    priceEur: 3000,
    change24hPercent: -1,
  );

  test('Portfolio totals and shares', () {
    const portfolio = Portfolio([btc, eth]);
    expect(portfolio.totalEur, 46000);
    expect(portfolio.shareOf(eth), closeTo(6000 / 46000, 1e-9));
    expect(const Portfolio([]).shareOf(btc), 0);
  });

  test('portfolioProvider reads from the repository override', () async {
    final container = ProviderContainer(
      overrides: [
        portfolioRepositoryProvider.overrideWithValue(_FakeRepository(const Portfolio([btc]))),
      ],
    );
    addTearDown(container.dispose);

    final portfolio = await container.read(portfolioProvider.future);
    expect(portfolio.holdings, [btc]);
  });
}
