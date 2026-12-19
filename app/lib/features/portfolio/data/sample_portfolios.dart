import '../../../core/api/backend_client.dart';
import '../domain/holding.dart';
import '../domain/portfolio_repository.dart';

/// Fixed portfolios for demo mode (`--dart-define=DEMO_DATA=true`), tests and
/// Widgetbook. One per state the portfolio screen handles.
abstract final class SamplePortfolios {
  static final _synced = DateTime.utc(2026, 12, 18, 12);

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
    exchanges: [_bitvavo(ExchangeState.connected)],
    updatedAt: _synced,
  );

  /// Connected, but nothing in the account yet (a brand-new Bitvavo account).
  static final empty = Portfolio(
    holdings: const [],
    exchanges: [_bitvavo(ExchangeState.connected)],
    updatedAt: _synced,
  );

  /// Euros deposited, no coins bought yet.
  static final cashOnly = Portfolio(
    holdings: const [],
    cashEur: 150,
    exchanges: [_bitvavo(ExchangeState.connected)],
    updatedAt: _synced,
  );

  /// No API key set up yet.
  static final notConfigured = Portfolio(
    holdings: const [],
    exchanges: [_bitvavo(ExchangeState.notConfigured)],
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
    ],
    updatedAt: _synced,
  );
}

/// Serves a fixed portfolio, or throws when given an error. Connecting
/// accepts any key except `bad`, then shows the empty connected account.
class SamplePortfolioRepository implements PortfolioRepository {
  SamplePortfolioRepository([Portfolio? portfolio, this.error])
    : portfolio = portfolio ?? SamplePortfolios.full;

  Portfolio portfolio;
  final BackendUnavailableException? error;

  @override
  Future<Portfolio> fetchPortfolio() async {
    if (error != null) throw error!;
    return portfolio;
  }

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
    portfolio = SamplePortfolios.empty;
  }
}
