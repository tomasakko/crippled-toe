import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:http/http.dart' as http;

import '../../../core/async/collect_latest.dart';
import '../../../core/config/app_config.dart';
import '../data/api_portfolio_repository.dart';
import '../data/sample_portfolios.dart';
import '../data/signalr_live_price_source.dart';
import '../data/simulated_live_price_source.dart';
import '../domain/holding.dart';
import '../domain/live_prices.dart';
import '../domain/portfolio_repository.dart';

/// The backend in normal runs, sample data in demo mode. Tests and Widgetbook
/// swap it with an override.
final portfolioRepositoryProvider = Provider<PortfolioRepository>((ref) {
  if (AppConfig.demoData) return SamplePortfolioRepository();
  final client = http.Client();
  ref.onDispose(client.close);
  return ApiPortfolioRepository(baseUrl: Uri.parse(AppConfig.apiBaseUrl), client: client);
});

final portfolioProvider = FutureProvider<Portfolio>(
  (ref) => ref.watch(portfolioRepositoryProvider).fetchPortfolio(),
);

/// The 1D / 1W / 1Y toggle on the portfolio screen.
final changePeriodProvider = NotifierProvider<ChangePeriodNotifier, ChangePeriod>(
  ChangePeriodNotifier.new,
);

class ChangePeriodNotifier extends Notifier<ChangePeriod> {
  @override
  ChangePeriod build() => ChangePeriod.day;

  void select(ChangePeriod period) => state = period;
}

/// Live prices from the backend's price hub, or simulated ones in demo mode.
final livePriceSourceProvider = Provider<LivePriceSource>((ref) {
  if (AppConfig.demoData) {
    return SimulatedLivePriceSource(
      startPrices: {
        for (final holding in SamplePortfolios.holdings) holding.symbol: ?holding.priceEur,
      },
    );
  }
  return SignalRLivePriceSource(baseUrl: Uri.parse(AppConfig.apiBaseUrl));
});

/// The tickers on screen, sorted and joined, so the live stream restarts only
/// when the set of coins changes, not on every refresh.
final _watchedSymbolsProvider = Provider<String>((ref) {
  final holdings = ref.watch(portfolioProvider.select((portfolio) => portfolio.value?.holdings));
  return ((holdings ?? const <Holding>[]).map((holding) => holding.symbol).toList()..sort()).join(
    ',',
  );
});

/// How often the screen takes in new live prices; a burst of ticks costs one rebuild.
const livePriceRefresh = Duration(milliseconds: 500);

/// Latest live price per ticker for the coins in the portfolio.
final livePricesProvider = StreamProvider<Map<String, PriceTick>>((ref) {
  final watched = ref.watch(_watchedSymbolsProvider);
  if (watched.isEmpty) return Stream.value(const {});
  return collectLatest(
    ref.watch(livePriceSourceProvider).watch(watched.split(',').toSet()),
    keyOf: (tick) => tick.symbol,
    window: livePriceRefresh,
  );
});
