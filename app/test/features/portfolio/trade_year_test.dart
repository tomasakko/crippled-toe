import 'dart:typed_data';

import 'package:crippled_toe/core/api/backend_client.dart';
import 'package:crippled_toe/core/files/file_saver.dart';
import 'package:crippled_toe/core/format/time.dart';
import 'package:crippled_toe/features/portfolio/data/api_portfolio_repository.dart';
import 'package:crippled_toe/features/portfolio/data/sample_portfolios.dart';
import 'package:crippled_toe/features/portfolio/domain/trade_year.dart';
import 'package:crippled_toe/features/portfolio/presentation/portfolio_providers.dart';
import 'package:crippled_toe/features/portfolio/presentation/trade_year_sheet.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';
import 'package:material_ui/material_ui.dart';
import 'package:suite_ui/suite_ui.dart';

/// Has trades this year only; remembers what was asked.
class _YearRepository extends SamplePortfolioRepository {
  final asked = <int>[];
  bool exportFails = false;

  @override
  Future<TradeYear> fetchTradeYear(int year) async {
    asked.add(year);
    if (year == DateTime.now().year) return SamplePortfolios.tradeYear(year);
    return TradeYear(
      year: year,
      spentEur: 0,
      receivedEur: 0,
      feesEur: 0,
      coins: const [],
      trades: const [],
      warnings: const ['Your Kraken buys and sells could not be read.'],
    );
  }

  @override
  Future<Uint8List> exportTradeYear(int year) async {
    if (exportFails) throw const BackendUnavailableException('The backend is gone.');
    return Uint8List.fromList([year % 100]);
  }
}

void main() {
  final thisYear = DateTime.now().year;

  Future<List<(String, List<int>)>> pumpSheet(
    WidgetTester tester,
    _YearRepository repository, {
    bool userSaves = true,
  }) async {
    final saved = <(String, List<int>)>[];
    await tester.pumpWidget(
      ProviderScope(
        overrides: [
          portfolioRepositoryProvider.overrideWithValue(repository),
          fileSaverProvider.overrideWithValue((name, _, bytes) async {
            if (userSaves) saved.add((name, bytes));
            return userSaves;
          }),
        ],
        child: MaterialApp(
          theme: SuiteTheme.cyber(),
          home: const Scaffold(body: TradeYearSheet()),
        ),
      ),
    );
    await tester.pumpAndSettle();
    return saved;
  }

  testWidgets('this year shows totals, coins and trades; another year its own', (tester) async {
    final repository = _YearRepository();
    await pumpSheet(tester, repository);

    expect(find.text('€250.00'), findsOneWidget);
    expect(find.text('on average €80,000.00'), findsOneWidget);
    expect(find.text('Sold 0.4'), findsOneWidget);
    await tester.scrollUntilVisible(find.text('3 Nov, 09:05 · Bitvavo'), 200);

    await tester.tap(find.byKey(Key('year-${thisYear - 1}')));
    await tester.pumpAndSettle();
    expect(find.text('No buys or sells in ${thisYear - 1}.'), findsOneWidget);
    expect(find.text('Your Kraken buys and sells could not be read.'), findsOneWidget);
    expect(repository.asked, [thisYear, thisYear - 1]);
  });

  testWidgets('the export saves the file of the year on screen', (tester) async {
    final saved = await pumpSheet(tester, _YearRepository());

    await tester.tap(find.byKey(Key('year-${thisYear - 2}')));
    await tester.pumpAndSettle();
    await tester.tap(find.byKey(const Key('export-year')));
    await tester.pumpAndSettle();

    final (name, bytes) = saved.single;
    expect(name, 'crippled-toe-${thisYear - 2}.xlsx');
    expect(bytes, [(thisYear - 2) % 100]);
    expect(find.text('Saved.'), findsOneWidget);
  });

  testWidgets('a cancelled save says nothing and a failed export says why', (tester) async {
    final repository = _YearRepository();
    await pumpSheet(tester, repository, userSaves: false);

    await tester.tap(find.byKey(const Key('export-year')));
    await tester.pumpAndSettle();
    expect(find.text('Saved.'), findsNothing);

    repository.exportFails = true;
    await tester.tap(find.byKey(const Key('export-year')));
    await tester.pumpAndSettle();
    expect(find.text('The backend is gone.'), findsOneWidget);
  });

  test('the backend answer becomes a year, and the export stays raw bytes', () async {
    final repository = ApiPortfolioRepository(
      BackendClient(
        baseUrl: Uri.parse('http://localhost:5080'),
        client: MockClient(
          (request) async => request.url.path == '/api/portfolio/years/2026/export'
              ? http.Response.bytes([80, 75], 200)
              : http.Response(
                  '{"year":2026,"spentEur":50,"receivedEur":0,"feesEur":0.1,"warnings":[],'
                  '"coins":[{"symbol":"BTC","boughtAmount":0.001,"spentEur":50,"soldAmount":0,"receivedEur":0,"averageBuyPriceEur":50000}],'
                  '"trades":[{"side":"sell","symbol":"BTC","amount":0.001,"totalEur":50,"feeEur":null,"at":"2026-03-01T09:00:00+01:00","exchange":"Kraken"}]}',
                  200,
                ),
        ),
      ),
    );

    final year = await repository.fetchTradeYear(2026);
    expect((year.spentEur, year.coins.single.averageBuyPriceEur), (50, 50000));
    final trade = year.trades.single;
    expect((trade.isBuy, trade.exchange), (false, 'Kraken'));
    expect(trade.at, DateTime.utc(2026, 3, 1, 8));
    expect(await repository.exportTradeYear(2026), [80, 75]);
  });

  test('formatDayAndTime', () {
    expect(formatDayAndTime(DateTime(2026, 3, 3, 9, 5)), '3 Mar, 09:05');
  });
}
