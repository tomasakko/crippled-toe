import 'package:crippled_toe/core/theme/app_theme.dart';
import 'package:crippled_toe/features/portfolio/data/sample_portfolios.dart';
import 'package:crippled_toe/features/portfolio/domain/holding.dart';
import 'package:crippled_toe/features/portfolio/domain/portfolio_repository.dart';
import 'package:crippled_toe/features/portfolio/presentation/portfolio_providers.dart';
import 'package:crippled_toe/features/portfolio/presentation/portfolio_screen.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';

Future<void> pumpScreen(
  WidgetTester tester,
  SamplePortfolioRepository repository, {
  Size size = const Size(390, 844),
}) async {
  tester.view.physicalSize = size;
  tester.view.devicePixelRatio = 1;
  addTearDown(tester.view.reset);
  await tester.pumpWidget(
    ProviderScope(
      overrides: [portfolioRepositoryProvider.overrideWithValue(repository)],
      child: MaterialApp(theme: AppTheme.cyber(), home: const PortfolioScreen()),
    ),
  );
  await tester.pumpAndSettle();
}

void main() {
  testWidgets('holdings: P&L, donut total, coin rows and cash', (tester) async {
    await pumpScreen(tester, SamplePortfolioRepository(SamplePortfolios.full));

    expect(find.text('PROFIT & LOSS · TODAY'), findsOneWidget);
    expect(find.byKey(const Key('pnl-amount')), findsOneWidget);
    expect(find.text('Bitvavo · synced 0 min ago'), findsNothing); // uses real "ago" text
    expect(find.textContaining('Bitvavo · synced'), findsOneWidget);
    expect(find.text('Bitcoin'), findsOneWidget);
    expect(find.text('0.0221 BTC'), findsOneWidget);
    expect(find.text('24H CHANGE'), findsOneWidget);

    await tester.scrollUntilVisible(find.text('Euro cash'), 200);
    expect(find.text('Euro cash'), findsOneWidget);
  });

  testWidgets('period toggle switches the headline and change column', (tester) async {
    await pumpScreen(tester, SamplePortfolioRepository(SamplePortfolios.full));

    await tester.tap(find.byKey(const Key('period-1Y')));
    await tester.pumpAndSettle();

    expect(find.text('PROFIT & LOSS · THIS YEAR'), findsOneWidget);
    expect(find.text('1Y CHANGE'), findsOneWidget);
    // Kaspa has no 1Y history in the sample: shown as a dash, not 0%.
    await tester.scrollUntilVisible(find.text('Kaspa'), 200);
    expect(find.text('—'), findsWidgets);
  });

  testWidgets('connected but empty account: empty wallet panel', (tester) async {
    await pumpScreen(tester, SamplePortfolioRepository(SamplePortfolios.empty));

    expect(find.byKey(const Key('empty-wallet')), findsOneWidget);
    expect(find.text('YOUR WALLET IS EMPTY'), findsOneWidget);
    expect(find.text('See where to start'), findsOneWidget);
    expect(find.text('PROFIT & LOSS · TODAY'), findsNothing);
  });

  testWidgets('cash only: total and ready-to-invest panel', (tester) async {
    await pumpScreen(tester, SamplePortfolioRepository(SamplePortfolios.cashOnly));

    expect(find.text('€150.00'), findsOneWidget);
    expect(find.text('€150.00 READY TO INVEST'), findsOneWidget);
  });

  testWidgets('no key yet: connect steps', (tester) async {
    await pumpScreen(tester, SamplePortfolioRepository(SamplePortfolios.notConfigured));

    expect(find.byKey(const Key('connect-bitvavo')), findsOneWidget);
    expect(find.textContaining('View access only'), findsOneWidget);
    expect(find.textContaining('Bitvavo · not connected'), findsOneWidget);
  });

  testWidgets('rejected key: error panel with Bitvavo\'s message', (tester) async {
    await pumpScreen(tester, SamplePortfolioRepository(SamplePortfolios.keyRejected));

    expect(find.byKey(const Key('exchange-error-bitvavo')), findsOneWidget);
    expect(find.textContaining('No active API key found.'), findsOneWidget);
  });

  testWidgets('backend down: message with hint and retry', (tester) async {
    await pumpScreen(
      tester,
      SamplePortfolioRepository(
        null,
        const PortfolioUnavailableException("Can't reach the backend.", hint: 'Start it.'),
      ),
    );

    expect(find.byKey(const Key('backend-unreachable')), findsOneWidget);
    expect(find.textContaining('Start it.'), findsOneWidget);
    expect(find.text('Try again'), findsOneWidget);
  });

  testWidgets('desktop: headline and donut side by side', (tester) async {
    await pumpScreen(
      tester,
      SamplePortfolioRepository(SamplePortfolios.full),
      size: const Size(1440, 900),
    );

    final headline = tester.getTopLeft(find.text('PROFIT & LOSS · TODAY'));
    final total = tester.getTopLeft(find.byKey(const Key('portfolio-total')));
    expect(total.dx, greaterThan(headline.dx + 300));
    expect((total.dy - headline.dy).abs(), lessThan(150));
  });

  test('all sample states are distinct', () {
    expect(
      {
        SamplePortfolios.full,
        SamplePortfolios.empty,
        SamplePortfolios.cashOnly,
        SamplePortfolios.notConfigured,
        SamplePortfolios.keyRejected,
      }.map((p) => p.exchanges.single.state).toSet(),
      ExchangeState.values.toSet(),
    );
  });
}
