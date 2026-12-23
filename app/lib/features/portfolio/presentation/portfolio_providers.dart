import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../../../core/api/backend_providers.dart';
import '../../../core/async/collect_latest.dart';
import '../../../core/config/app_config.dart';
import '../data/api_portfolio_repository.dart';
import '../data/sample_portfolios.dart';
import '../data/signalr_live_price_source.dart';
import '../data/simulated_live_price_source.dart';
import '../domain/holding.dart';
import '../domain/live_prices.dart';
import '../domain/portfolio_repository.dart';
import '../domain/price_history.dart';
import '../domain/trade_year.dart';
import '../domain/wallet_address.dart';

/// The backend in normal runs, sample data in demo mode. Tests and Widgetbook
/// swap it with an override.
final portfolioRepositoryProvider = Provider<PortfolioRepository>((ref) {
  if (AppConfig.demoData) return DemoPortfolioRepository();
  return ApiPortfolioRepository(ref.watch(backendClientProvider));
});

final portfolioProvider = FutureProvider<Portfolio>(
  (ref) => ref.watch(portfolioRepositoryProvider).fetchPortfolio(),
);

/// Hands keys to the backend and reads the wallet again after a change.
final exchangeKeysProvider = Provider<ExchangeKeys>(ExchangeKeys.new);

class ExchangeKeys {
  const ExchangeKeys(this._ref);

  final Ref _ref;

  /// A form callback that connects [exchangeId] with the key and secret it gets.
  Future<void> Function(String apiKey, String apiSecret) connectTo(String exchangeId) =>
      (apiKey, apiSecret) async {
        await _ref
            .read(portfolioRepositoryProvider)
            .connectExchange(exchangeId, apiKey: apiKey, apiSecret: apiSecret);
        _ref.invalidate(portfolioProvider);
      };

  Future<void> disconnect(String exchangeId) async {
    await _ref.read(portfolioRepositoryProvider).disconnectExchange(exchangeId);
    _ref.invalidate(portfolioProvider);
  }
}

/// The public addresses that count towards the portfolio, read again each time Settings opens.
final walletAddressesProvider = FutureProvider.autoDispose<List<WalletAddress>>(
  (ref) => ref.watch(portfolioRepositoryProvider).fetchWalletAddresses(),
  retry: (_, _) => null,
);

/// Adds and removes public addresses and reads the wallet again after a change.
final walletChangesProvider = Provider<WalletChanges>(WalletChanges.new);

class WalletChanges {
  const WalletChanges(this._ref);

  final Ref _ref;

  Future<void> add(String address, String name) async {
    await _ref.read(portfolioRepositoryProvider).addWalletAddress(address, name: name);
    _refresh();
  }

  Future<void> remove(String id) async {
    await _ref.read(portfolioRepositoryProvider).removeWalletAddress(id);
    _refresh();
  }

  void _refresh() => _ref
    ..invalidate(walletAddressesProvider)
    ..invalidate(portfolioProvider);
}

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
  final backend = ref.watch(backendSettingsProvider);
  return SignalRLivePriceSource(baseUrl: backend.baseUrl, token: backend.token);
});

/// The most coins the backend streams to one connection and charts in one call.
const maxWatchedCoins = 50;
const maxChartedCoins = 25;

/// The tickers of the biggest holdings, sorted and joined, so what depends on them
/// restarts only when the set of coins changes, not on every refresh.
final _biggestSymbolsProvider = Provider.family<String, int>((ref, max) {
  final holdings = ref.watch(portfolioProvider.select((portfolio) => portfolio.value?.holdings));
  final symbols = (holdings ?? const <Holding>[]).take(max).map((holding) => holding.symbol);
  return (symbols.toList()..sort()).join(',');
});

/// How often the screen takes in new live prices; a burst of ticks costs one rebuild.
const livePriceRefresh = Duration(milliseconds: 500);

/// Latest live price per ticker for the coins in the portfolio. Has an error while the
/// line is down; the source keeps retrying, so Riverpod must not restart it as well.
final livePricesProvider = StreamProvider<Map<String, PriceTick>>((ref) {
  final watched = ref.watch(_biggestSymbolsProvider(maxWatchedCoins));
  if (watched.isEmpty) return Stream.value(const {});
  return collectLatest(
    ref.watch(livePriceSourceProvider).watch(watched.split(',').toSet()),
    keyOf: (tick) => tick.symbol,
    window: livePriceRefresh,
  );
}, retry: (_, _) => null);

/// Price charts for a comma-separated set of tickers over one range. Read
/// again when the screen refreshes (the backend caches the candles).
/// No automatic retry: a chart that can't load offers "Try again".
final priceHistoryProvider = FutureProvider.autoDispose
    .family<PriceHistory, ({String symbols, HistoryRange range})>(
      (ref, key) => ref
          .watch(portfolioRepositoryProvider)
          .fetchPriceHistory(key.symbols.split(','), key.range),
      retry: (_, _) => null,
    );

/// The wallet's worth per saved day. Extra information, so the screen leaves it out when it can't load.
final walletHistoryProvider = FutureProvider.autoDispose<List<PricePoint>>(
  (ref) => ref.watch(portfolioRepositoryProvider).fetchWalletHistory(),
  retry: (_, _) => null,
);

/// The buys and sells of one year. No automatic retry: the sheet offers "Try again".
final tradeYearProvider = FutureProvider.autoDispose.family<TradeYear, int>(
  (ref, year) => ref.watch(portfolioRepositoryProvider).fetchTradeYear(year),
  retry: (_, _) => null,
);

/// The price line in each coin row: the coins on screen over the selected
/// period. Empty while loading or when the charts can't be read.
final rowPriceHistoryProvider = Provider.autoDispose<PriceHistory>((ref) {
  final symbols = ref.watch(_biggestSymbolsProvider(maxChartedCoins));
  if (symbols.isEmpty) return const {};
  final range = ref.watch(changePeriodProvider).historyRange;
  return ref.watch(priceHistoryProvider((symbols: symbols, range: range))).value ?? const {};
});
