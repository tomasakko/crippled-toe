import 'dart:math';
import 'dart:typed_data';

import '../../../core/api/backend_client.dart';
import '../domain/holding.dart';
import '../domain/portfolio_repository.dart';
import '../domain/price_history.dart';
import '../domain/trade_year.dart';
import '../domain/wallet_address.dart';

/// Fixed portfolios for demo mode (`--dart-define=DEMO_DATA=true`), tests and
/// Widgetbook. One per state the portfolio screen handles.
abstract final class SamplePortfolios {
  static final _synced = DateTime.utc(2026, 12, 18, 12);

  static const _othersOff = [
    ExchangeStatus(id: 'kraken', name: 'Kraken', state: ExchangeState.notConfigured),
    ExchangeStatus(id: 'coinbase', name: 'Coinbase', state: ExchangeState.notConfigured),
  ];

  static ExchangeStatus _bitvavo(ExchangeState state, {String? message}) => ExchangeStatus(
    id: 'bitvavo',
    name: 'Bitvavo',
    state: state,
    syncedAt: state == ExchangeState.connected ? _synced : null,
    message: message,
  );

  static const holdings = [
    Holding(
      symbol: 'BTC',
      name: 'Bitcoin',
      amount: 0.0221,
      priceEur: 83250,
      change1dPercent: 1.8,
      change1wPercent: -3.2,
      change1yPercent: 62,
    ),
    Holding(
      symbol: 'ETH',
      name: 'Ethereum',
      amount: 0.31,
      priceEur: 3096,
      staked: 0.1,
      change1dPercent: -0.9,
      change1wPercent: 2.4,
      change1yPercent: 18.5,
    ),
    Holding(
      symbol: 'SOL',
      name: 'Solana',
      amount: 3.4,
      priceEur: 147,
      change1dPercent: 4.6,
      change1wPercent: 9.1,
      change1yPercent: 41.3,
    ),
    Holding(
      symbol: 'KAS',
      name: 'Kaspa',
      amount: 2400,
      priceEur: 0.0875,
      change1dPercent: -2.3,
      change1wPercent: -5.8,
      change1yPercent: null,
    ),
    Holding(
      symbol: 'XRP',
      name: 'XRP',
      amount: 64,
      priceEur: 2.19,
      change1dPercent: 0.4,
      change1wPercent: 1.1,
      change1yPercent: 23.7,
    ),
  ];

  /// A few coins plus some cash.
  static final full = Portfolio(
    holdings: holdings,
    cashEur: 42.5,
    exchanges: [_bitvavo(ExchangeState.connected), ..._othersOff],
    updatedAt: _synced,
  );

  /// [full] for demo mode: named as a demo and synced at [now].
  static Portfolio demo(DateTime now) => Portfolio(
    holdings: holdings,
    cashEur: full.cashEur,
    exchanges: [
      ExchangeStatus(
        id: 'demo',
        name: 'Demo wallet',
        state: ExchangeState.connected,
        syncedAt: now,
      ),
    ],
    updatedAt: now,
  );

  /// Connected, but nothing in the account yet (a brand-new Bitvavo account).
  static final empty = Portfolio(
    holdings: const [],
    exchanges: [_bitvavo(ExchangeState.connected), ..._othersOff],
    updatedAt: _synced,
  );

  /// Euros deposited, no coins bought yet.
  static final cashOnly = Portfolio(
    holdings: const [],
    cashEur: 150,
    exchanges: [_bitvavo(ExchangeState.connected), ..._othersOff],
    updatedAt: _synced,
  );

  /// No API key set up yet.
  static final notConfigured = Portfolio(
    holdings: const [],
    exchanges: [_bitvavo(ExchangeState.notConfigured), ..._othersOff],
    updatedAt: _synced,
  );

  /// The key was rejected.
  static final keyRejected = Portfolio(
    holdings: const [],
    exchanges: [
      _bitvavo(
        ExchangeState.error,
        message:
            'Bitvavo refused the API key. Check the key and secret, that the key has '
            'View access, and the IP whitelist. Bitvavo says: "No active API key found." (code 305).',
      ),
      ..._othersOff,
    ],
    updatedAt: _synced,
  );

  /// Saved days up to yesterday; the PC was off for a few of them.
  static List<PricePoint> walletHistory(DateTime now) => [
    for (final (daysAgo, totalEur) in const [
      (18, 3410.0),
      (17, 3446.5),
      (16, 3431.2),
      (14, 3505.9),
      (13, 3488.4),
      (10, 3564.0),
      (9, 3541.7),
      (7, 3598.3),
      (6, 3620.6),
      (4, 3577.1),
      (2, 3652.8),
      (1, 3669.0),
    ])
      PricePoint(DateTime(now.year, now.month, now.day - daysAgo), totalEur),
  ];

  /// A few buys and one sale in every year.
  static TradeYear tradeYear(int year) => TradeYear(
    year: year,
    spentEur: 250,
    receivedEur: 59.85,
    feesEur: 0.77,
    coins: const [
      CoinTotals(symbol: 'BTC', boughtAmount: 0.0025, spentEur: 200, averageBuyPriceEur: 80000),
      CoinTotals(symbol: 'SOL', soldAmount: 0.4, receivedEur: 59.85),
      CoinTotals(symbol: 'KAS', boughtAmount: 625, spentEur: 50, averageBuyPriceEur: 0.08),
    ],
    trades: [
      Trade(
        isBuy: true,
        symbol: 'BTC',
        amount: 0.00123,
        totalEur: 100,
        at: DateTime(year, 11, 3, 9, 5),
        exchange: 'Bitvavo',
      ),
      Trade(
        isBuy: false,
        symbol: 'SOL',
        amount: 0.4,
        totalEur: 59.85,
        at: DateTime(year, 8, 21, 20, 14),
        exchange: 'Kraken',
      ),
      Trade(
        isBuy: true,
        symbol: 'KAS',
        amount: 625,
        totalEur: 50,
        at: DateTime(year, 5, 12, 18, 40),
        exchange: 'Bitvavo',
      ),
      Trade(
        isBuy: true,
        symbol: 'BTC',
        amount: 0.00127,
        totalEur: 100,
        at: DateTime(year, 2, 1, 10),
        exchange: 'Bitvavo',
      ),
    ],
  );

  /// A made-up but steady chart for [holding] that ends at its price at [end]
  /// and starts where its change for [range] says (1M follows twice the 1W change).
  static List<PricePoint> history(Holding holding, HistoryRange range, DateTime end) {
    final price = holding.priceEur;
    if (price == null) return const [];
    final (count, step) = switch (range) {
      HistoryRange.day => (96, const Duration(minutes: 15)),
      HistoryRange.week => (168, const Duration(hours: 1)),
      HistoryRange.month => (180, const Duration(hours: 4)),
      HistoryRange.year => (365, const Duration(days: 1)),
    };
    final week = holding.change1wPercent;
    final percent =
        switch (range) {
          HistoryRange.day => holding.change1dPercent,
          HistoryRange.week => holding.change1wPercent,
          HistoryRange.month => week == null ? null : week * 2,
          HistoryRange.year => holding.change1yPercent,
        } ??
        0;

    // A random walk pinned to both ends, on a log scale so prices stay positive.
    final seed = holding.symbol.codeUnits.fold(range.index, (sum, unit) => sum * 31 + unit);
    final random = Random(seed);
    final walk = [0.0];
    for (var i = 1; i < count; i++) {
      walk.add(walk.last + random.nextDouble() - 0.5);
    }
    final logStart = log(price / (1 + percent / 100));
    final logEnd = log(price);
    const wiggle = 0.008;
    return [
      for (var i = 0; i < count; i++)
        PricePoint(
          end.subtract(step * (count - 1 - i)),
          exp(
            logStart +
                (logEnd - logStart) * i / (count - 1) +
                (walk[i] - walk.last * i / (count - 1)) * wiggle,
          ),
        ),
    ];
  }
}

/// Serves a fixed portfolio, or throws when given an error. Connecting
/// accepts any key except `bad`, then shows the empty connected account.
class SamplePortfolioRepository implements PortfolioRepository {
  SamplePortfolioRepository([Portfolio? portfolio, this.error])
    : portfolio = portfolio ?? SamplePortfolios.full;

  Portfolio portfolio;
  final BackendUnavailableException? error;

  /// Addresses followed through this repository.
  final walletAddresses = <WalletAddress>[];

  /// Exchanges connected through this repository, for tests.
  final connectedIds = <String>{};

  @override
  Future<Portfolio> fetchPortfolio() async {
    if (error != null) throw error!;
    return portfolio;
  }

  @override
  Future<PriceHistory> fetchPriceHistory(List<String> symbols, HistoryRange range) async {
    if (error != null) throw error!;
    final now = DateTime.now();
    return {
      for (final holding in portfolio.holdings)
        if (symbols.contains(holding.symbol) && holding.hasPrice)
          holding.symbol: SamplePortfolios.history(holding, range, now),
    };
  }

  @override
  Future<List<PricePoint>> fetchWalletHistory() async =>
      SamplePortfolios.walletHistory(DateTime.now());

  @override
  Future<TradeYear> fetchTradeYear(int year) async {
    if (error != null) throw error!;
    return SamplePortfolios.tradeYear(year);
  }

  @override
  Future<Uint8List> exportTradeYear(int year) async => Uint8List(0);

  @override
  Future<void> connectExchange(
    String exchangeId, {
    required String apiKey,
    required String apiSecret,
  }) async {
    if (apiKey == 'bad') {
      throw const ExchangeConnectException(
        'Bitvavo refused the API key. Bitvavo says: "API Key must be of length 64." (code 301).',
      );
    }
    connectedIds.add(exchangeId);
    portfolio = SamplePortfolios.empty;
  }

  @override
  Future<void> disconnectExchange(String exchangeId) async {
    connectedIds.remove(exchangeId);
    portfolio = SamplePortfolios.notConfigured;
  }

  @override
  Future<List<WalletAddress>> fetchWalletAddresses() async => [...walletAddresses];

  @override
  Future<void> addWalletAddress(String address, {String name = ''}) async {
    if (address == 'bad') throw const ExchangeConnectException('This is not an address.');
    walletAddresses.add(
      WalletAddress(id: address, symbol: 'BTC', address: address, name: name, amount: 0.05),
    );
    portfolio = SamplePortfolios.full;
  }

  @override
  Future<void> removeWalletAddress(String id) async =>
      walletAddresses.removeWhere((wallet) => wallet.id == id);
}

/// Demo mode's wallet: synced on every refresh, like the real one.
class DemoPortfolioRepository extends SamplePortfolioRepository {
  @override
  Future<Portfolio> fetchPortfolio() async => SamplePortfolios.demo(DateTime.now());
}
