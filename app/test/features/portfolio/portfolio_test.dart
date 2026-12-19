import 'dart:convert';

import 'package:crippled_toe/core/api/backend_client.dart';
import 'package:crippled_toe/features/portfolio/data/api_portfolio_repository.dart';
import 'package:crippled_toe/features/portfolio/data/sample_portfolios.dart';
import 'package:crippled_toe/features/portfolio/domain/holding.dart';
import 'package:crippled_toe/features/portfolio/domain/portfolio_repository.dart';
import 'package:crippled_toe/features/portfolio/presentation/portfolio_providers.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';

void main() {
  const btc = Holding(
    symbol: 'BTC',
    name: 'Bitcoin',
    amount: 0.5,
    priceEur: 80000,
    change1dPercent: 25,
  );
  const eth = Holding(
    symbol: 'ETH',
    name: 'Ethereum',
    amount: 2,
    priceEur: 3000,
    change1dPercent: -25,
    change1wPercent: 50,
  );
  const unpriced = Holding(symbol: 'NOPE', name: 'NOPE', amount: 5, priceEur: null);

  group('Portfolio', () {
    test('totals include cash, unpriced coins count as zero', () {
      const portfolio = Portfolio(holdings: [btc, eth, unpriced], cashEur: 4000);
      expect(portfolio.coinsEur, 46000);
      expect(portfolio.totalEur, 50000);
      expect(portfolio.shareOf(eth), closeTo(6000 / 50000, 1e-9));
      expect(portfolio.cashShare, closeTo(0.08, 1e-9));
      expect(portfolio.shareOf(unpriced), 0);
      expect(const Portfolio(holdings: []).shareOf(btc), 0);
    });

    test('period P&L is the value change of what you hold now', () {
      const portfolio = Portfolio(holdings: [btc, eth]);
      // BTC: 40000 now, 32000 a day ago. ETH: 6000 now, 8000 a day ago.
      final day = portfolio.change(ChangePeriod.day)!;
      expect(day.eur, closeTo(46000 - 40000, 1e-6));
      expect(day.percent, closeTo(15, 1e-9));
      // Only ETH has a 1W change: 6000 now, 4000 a week ago.
      final week = portfolio.change(ChangePeriod.week)!;
      expect(week.eur, closeTo(2000, 1e-6));
      expect(portfolio.change(ChangePeriod.year), isNull);
    });

    test('empty and connection states', () {
      expect(SamplePortfolios.empty.isEmpty, isTrue);
      expect(SamplePortfolios.empty.anyConnected, isTrue);
      expect(SamplePortfolios.cashOnly.isEmpty, isFalse);
      expect(SamplePortfolios.notConfigured.noneConfigured, isTrue);
      expect(SamplePortfolios.keyRejected.failing.single.id, 'bitvavo');
      expect(SamplePortfolios.full.noneConfigured, isFalse);
    });
  });

  group('ApiPortfolioRepository', () {
    // Shape of the backend's GET /api/portfolio (PortfolioSnapshot).
    const backendJson = {
      'currency': 'EUR',
      'updatedAt': '2026-12-18T12:00:00+00:00',
      'totalEur': 658.5,
      'cashEur': 25.5,
      'holdings': [
        {
          'symbol': 'ETH',
          'name': 'Ethereum',
          'amount': 0.2,
          'available': 0.1,
          'inOrder': 0,
          'staked': 0.1,
          'priceEur': 2850,
          'valueEur': 570,
          'change1DPercent': -5,
          'change1WPercent': null,
          'change1YPercent': null,
          'sources': ['bitvavo'],
        },
        {
          'symbol': 'NOPE',
          'name': 'NOPE',
          'amount': 5,
          'available': 5,
          'inOrder': 0,
          'staked': 0,
          'priceEur': null,
          'valueEur': null,
          'change1DPercent': null,
          'change1WPercent': null,
          'change1YPercent': null,
          'sources': ['bitvavo'],
        },
      ],
      'exchanges': [
        {
          'id': 'bitvavo',
          'name': 'Bitvavo',
          'state': 'connected',
          'syncedAt': '2026-12-18T12:00:00+00:00',
          'message': null,
        },
      ],
      'warnings': ['Some coins have no euro price on Bitvavo, so they are not in the total.'],
    };

    ApiPortfolioRepository repo(MockClientHandler handler) => ApiPortfolioRepository(
      BackendClient(baseUrl: Uri.parse('http://localhost:5080'), client: MockClient(handler)),
    );

    test('reads the backend snapshot', () async {
      Uri? asked;
      final portfolio = await repo((request) async {
        asked = request.url;
        return http.Response(jsonEncode(backendJson), 200);
      }).fetchPortfolio();

      expect(asked.toString(), 'http://localhost:5080/api/portfolio');
      expect(portfolio.cashEur, 25.5);
      expect(portfolio.holdings.map((h) => h.symbol), ['ETH', 'NOPE']);
      final eth = portfolio.holdings.first;
      expect((eth.amount, eth.staked, eth.priceEur, eth.change1dPercent), (0.2, 0.1, 2850.0, -5.0));
      expect(eth.change1wPercent, isNull);
      expect(portfolio.holdings.last.hasPrice, isFalse);
      expect(portfolio.exchanges.single.state, ExchangeState.connected);
      expect(portfolio.exchanges.single.syncedAt, DateTime.utc(2026, 12, 18, 12));
      expect(portfolio.warnings, hasLength(1));
      expect(portfolio.totalEur, closeTo(570 + 25.5, 1e-9));
    });

    test('maps exchange states', () {
      Portfolio withState(String state) => parsePortfolio({
        'exchanges': [
          {'id': 'bitvavo', 'name': 'Bitvavo', 'state': state, 'message': 'x'},
        ],
      });
      expect(withState('notConfigured').exchanges.single.state, ExchangeState.notConfigured);
      expect(withState('error').exchanges.single.state, ExchangeState.error);
      expect(withState('error').exchanges.single.message, 'x');
    });

    test('backend down becomes BackendUnavailableException with a hint', () async {
      final r = repo((_) async => throw http.ClientException('Connection refused'));
      await expectLater(
        r.fetchPortfolio(),
        throwsA(
          isA<BackendUnavailableException>()
              .having((e) => e.message, 'message', contains("Can't reach the backend"))
              .having((e) => e.hint, 'hint', contains('dotnet run')),
        ),
      );
    });

    test('connectExchange sends the key once and accepts 204', () async {
      late http.Request sent;
      await repo((request) async {
        sent = request;
        return http.Response('', 204);
      }).connectExchange('bitvavo', apiKey: 'k', apiSecret: 's');

      expect(sent.method, 'PUT');
      expect(sent.url.toString(), 'http://localhost:5080/api/exchanges/bitvavo/credentials');
      expect(jsonDecode(sent.body), {'apiKey': 'k', 'apiSecret': 's'});
    });

    test('a refused key becomes ExchangeConnectException with the reason', () async {
      final r = repo(
        (_) async => http.Response(jsonEncode({'detail': 'Bitvavo refused the API key.'}), 422),
      );
      await expectLater(
        r.connectExchange('bitvavo', apiKey: 'k', apiSecret: 's'),
        throwsA(
          isA<ExchangeConnectException>().having(
            (e) => e.message,
            'message',
            'Bitvavo refused the API key.',
          ),
        ),
      );
    });

    test('connectExchange with the backend down becomes BackendUnavailableException', () async {
      final r = repo((_) async => throw http.ClientException('Connection refused'));
      await expectLater(
        r.connectExchange('bitvavo', apiKey: 'k', apiSecret: 's'),
        throwsA(isA<BackendUnavailableException>()),
      );
    });

    test('server error and unreadable answers become BackendUnavailableException', () async {
      await expectLater(
        repo((_) async => http.Response('boom', 500)).fetchPortfolio(),
        throwsA(isA<BackendUnavailableException>()),
      );
      await expectLater(
        repo((_) async => http.Response('not json', 200)).fetchPortfolio(),
        throwsA(isA<BackendUnavailableException>()),
      );
    });
  });

  test('portfolioProvider reads from the repository override', () async {
    final container = ProviderContainer(
      overrides: [
        portfolioRepositoryProvider.overrideWithValue(
          SamplePortfolioRepository(const Portfolio(holdings: [btc])),
        ),
      ],
    );
    addTearDown(container.dispose);

    final portfolio = await container.read(portfolioProvider.future);
    expect(portfolio.holdings, [btc]);
  });
}
