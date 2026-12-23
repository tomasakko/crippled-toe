import 'dart:convert';

import 'package:crippled_toe/core/api/backend_client.dart';
import 'package:crippled_toe/features/portfolio/data/api_portfolio_repository.dart';
import 'package:crippled_toe/features/portfolio/data/sample_portfolios.dart';
import 'package:crippled_toe/features/portfolio/domain/holding.dart';
import 'package:crippled_toe/features/portfolio/domain/price_history.dart';
import 'package:crippled_toe/features/portfolio/presentation/widgets/price_chart.dart';
import 'package:crippled_toe/features/portfolio/presentation/widgets/wallet_history_panel.dart';
import 'package:flutter/gestures.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';
import 'package:material_ui/material_ui.dart';
import 'package:suite_ui/suite_ui.dart';

import 'portfolio_screen_test.dart' show pumpScreen;

/// Sample charts, except [failing] which makes the backend look down.
class _ChartRepository extends SamplePortfolioRepository {
  _ChartRepository({this.failing = false}) : super(SamplePortfolios.full);

  bool failing;
  final asked = <(String, HistoryRange)>[];
  List<PricePoint> walletHistory = const [];

  @override
  Future<List<PricePoint>> fetchWalletHistory() async => walletHistory;

  @override
  Future<PriceHistory> fetchPriceHistory(List<String> symbols, HistoryRange range) {
    asked.add((symbols.join(','), range));
    if (failing) throw const BackendUnavailableException('The backend is not running.');
    return super.fetchPriceHistory(symbols, range);
  }
}

void main() {
  group('ApiPortfolioRepository.fetchPriceHistory', () {
    test('asks for the coins and range and reads points oldest first', () async {
      Uri? asked;
      final repo = ApiPortfolioRepository(
        BackendClient(
          baseUrl: Uri.parse('http://localhost:5080'),
          client: MockClient((request) async {
            asked = request.url;
            return http.Response(
              jsonEncode({
                'range': '1W',
                'coins': {
                  'BTC': [
                    {'time': '2026-12-18T11:00:00+00:00', 'priceEur': 80000},
                    {'time': '2026-12-18T12:00:00+00:00', 'priceEur': 80500.5},
                  ],
                },
              }),
              200,
            );
          }),
        ),
      );

      final history = await repo.fetchPriceHistory(['BTC', 'ETH'], HistoryRange.week);

      expect(
        asked.toString(),
        'http://localhost:5080/api/prices/history?symbols=BTC%2CETH&range=1W',
      );
      expect(history.keys, ['BTC']);
      expect(history['BTC'], [
        PricePoint(DateTime.utc(2026, 12, 18, 11), 80000),
        PricePoint(DateTime.utc(2026, 12, 18, 12), 80500.5),
      ]);
    });
  });

  group('price history', () {
    final start = DateTime.utc(2026, 12, 18, 12);
    final points = [PricePoint(start, 100), PricePoint(start.add(const Duration(hours: 1)), 110)];

    test('ends at the live price when it is newer', () {
      final now = start.add(const Duration(hours: 2));
      expect(endingAtLivePrice(points, 120, now).last, PricePoint(now, 120));
      expect(endingAtLivePrice(points, null, now), points);
      expect(endingAtLivePrice(const [], 120, now), isEmpty);
      expect(endingAtLivePrice(points, 120, start), points);
    });

    test('sample charts end at the price and start at the period change', () {
      const btc = Holding(
        symbol: 'BTC',
        name: 'Bitcoin',
        amount: 1,
        priceEur: 110,
        change1wPercent: 10,
      );
      final chart = SamplePortfolios.history(btc, HistoryRange.week, start);
      expect(chart, hasLength(168));
      expect(chart.first.priceEur, closeTo(100, 1e-9));
      expect(chart.last.time, start);
      expect(chart.last.priceEur, closeTo(110, 1e-9));
      expect(SamplePortfolios.history(btc, HistoryRange.week, start), chart); // steady
    });

    test('chart times are as precise as the range', () {
      final at = DateTime(2026, 12, 18, 9, 5);
      expect(formatChartTime(at, HistoryRange.day), '09:05');
      expect(formatChartTime(at, HistoryRange.month), '18 Dec 09:05');
      expect(formatChartTime(at, HistoryRange.year), '18 Dec 2026');
    });

    test('each change period has its chart', () {
      expect(ChangePeriod.values.map((p) => p.historyRange), [
        HistoryRange.day,
        HistoryRange.week,
        HistoryRange.year,
      ]);
    });
  });

  group('wallet history', () {
    final monday = DateTime(2026, 12, 14);
    final points = [
      PricePoint(monday, 100),
      PricePoint(monday.add(const Duration(days: 1)), 110),
      PricePoint(monday.add(const Duration(days: 4)), 90),
    ];

    test('reads the saved days', () {
      expect(
        parseWalletHistory({
          'days': [
            {'readAt': '2026-12-23T00:05:00Z', 'totalEur': 99.5},
          ],
        }),
        [PricePoint(DateTime.utc(2026, 12, 23, 0, 5), 99.5)],
      );
    });

    test('missing days leave a gap in the chart', () {
      expect([for (var i = 0; i < 3; i++) timeShare(points, i)], [0, 0.25, 1]);
      expect(
        [
          for (final x in [-0.1, 0.2, 0.6, 0.7, 1.5]) nearestPoint(points, x),
        ],
        [0, 1, 1, 2, 2],
      );
    });

    testWidgets('shows on the portfolio screen, ending at the total now', (tester) async {
      final repo = _ChartRepository()..walletHistory = SamplePortfolios.walletHistory;
      await pumpScreen(tester, repo, size: const Size(1440, 2400));

      final panel = tester.widget<WalletHistoryPanel>(find.byType(WalletHistoryPanel));
      expect(panel.points, hasLength(SamplePortfolios.walletHistory.length + 1));
      expect(panel.points.last.priceEur, closeTo(SamplePortfolios.full.totalEur, 0.01));
      expect(
        find.descendant(of: find.byWidget(panel), matching: find.byType(PriceChart)),
        findsOneWidget,
      );
    });

    testWidgets('says the first day is saved instead of drawing a flat line', (tester) async {
      final repo = _ChartRepository()..walletHistory = [PricePoint(monday, 100)];
      await pumpScreen(tester, repo, size: const Size(1440, 2400));

      expect(find.textContaining('Your first day is saved'), findsOneWidget);
      expect(find.byType(PriceChart), findsNothing);
    });

    testWidgets('leaves the panel out when there is no history', (tester) async {
      await pumpScreen(tester, _ChartRepository());

      expect(find.byType(WalletHistoryPanel), findsNothing);
    });
  });

  group('on the portfolio screen', () {
    testWidgets('each coin row shows a price line for the selected period', (tester) async {
      final repo = _ChartRepository();
      await pumpScreen(tester, repo, size: const Size(1440, 2400));

      final lines = tester.widgetList<PriceSparkline>(find.byType(PriceSparkline)).toList();
      expect(lines, hasLength(SamplePortfolios.holdings.length));
      expect(lines.every((line) => line.points.length >= 2), isTrue);
      expect(repo.asked.single.$2, HistoryRange.day);
      expect(repo.asked.single.$1.split(',').toSet(), {'BTC', 'ETH', 'SOL', 'KAS', 'XRP'});

      await tester.tap(find.byKey(const Key('period-1Y')));
      await tester.pumpAndSettle();
      expect(repo.asked.last.$2, HistoryRange.year);
    });

    testWidgets('on a phone the price line runs under the row', (tester) async {
      await pumpScreen(tester, _ChartRepository());

      final line = find.byType(PriceSparkline).first;
      expect(tester.getSize(line).width, greaterThan(Tokens.sizeSparklineWidth));
      expect(tester.takeException(), isNull);
    });

    testWidgets('tapping a coin opens its chart, which switches range', (tester) async {
      final repo = _ChartRepository();
      await pumpScreen(tester, repo, size: const Size(1440, 2400));

      await tester.tap(find.byKey(const Key('coin-BTC')));
      await tester.pumpAndSettle();

      expect(find.text('BITCOIN PRICE'), findsOneWidget);
      expect(find.byType(PriceChart), findsOneWidget);
      expect(find.byKey(const Key('chart-time')), findsOneWidget);
      expect(find.text('now'), findsOneWidget);
      expect(find.byKey(const Key('chart-high')), findsOneWidget);
      expect(repo.asked.last, ('BTC', HistoryRange.day));

      await tester.tap(find.byKey(const Key('range-1M')));
      await tester.pumpAndSettle();
      expect(repo.asked.last, ('BTC', HistoryRange.month));
      expect(find.text('CHANGE 1M'), findsOneWidget);
    });

    testWidgets('dragging over the chart shows the price at that moment', (tester) async {
      await pumpScreen(tester, _ChartRepository(), size: const Size(1440, 2400));
      await tester.tap(find.byKey(const Key('coin-BTC')));
      await tester.pumpAndSettle();

      final gesture = await tester.startGesture(tester.getCenter(find.byType(PriceChart)));
      await gesture.moveBy(const Offset(-40, 0));
      await tester.pump();
      expect(find.text('now'), findsNothing);

      await gesture.up();
      await tester.pump();
      expect(find.text('now'), findsOneWidget);
    });

    testWidgets('a chart that gets shorter while a point is held shows the latest price', (
      tester,
    ) async {
      Widget chart(int count) => MaterialApp(
        theme: SuiteTheme.cyber(),
        home: Scaffold(
          body: PriceChart(
            points: [
              for (var i = 0; i < count; i++) PricePoint(DateTime.utc(2026, 12, 20, i), 100.0 + i),
            ],
            color: Tokens.colorCoinBtc,
            range: HistoryRange.day,
          ),
        ),
      );
      await tester.pumpWidget(chart(20));
      final corner = tester.getBottomRight(find.byType(PriceChart)) - const Offset(2, 20);
      final gesture = await tester.startGesture(corner);
      await tester.pump(kPressTimeout);
      await tester.pumpWidget(chart(5));

      expect(tester.takeException(), isNull);
      expect(find.text('€104.00'), findsOneWidget);
      await gesture.up();
    });

    testWidgets('a chart that fails to load offers to try again', (tester) async {
      final repo = _ChartRepository(failing: true);
      await pumpScreen(tester, repo, size: const Size(1440, 2400));
      expect(find.byType(PriceSparkline), findsNWidgets(SamplePortfolios.holdings.length));

      await tester.tap(find.byKey(const Key('coin-BTC')));
      await tester.pumpAndSettle();
      expect(find.text("CAN'T LOAD THE CHART"), findsOneWidget);

      repo.failing = false;
      await tester.tap(find.text('Try again'));
      await tester.pumpAndSettle();
      expect(find.byType(PriceChart), findsOneWidget);
    });
  });
}
