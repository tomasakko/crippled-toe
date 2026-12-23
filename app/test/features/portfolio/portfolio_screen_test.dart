import 'package:crippled_toe/core/api/backend_client.dart';
import 'package:crippled_toe/core/widgets/max_rows_list.dart';
import 'package:crippled_toe/features/news/data/sample_news.dart';
import 'package:crippled_toe/features/news/presentation/news_providers.dart';
import 'package:crippled_toe/features/portfolio/data/sample_portfolios.dart';
import 'package:crippled_toe/features/portfolio/domain/holding.dart';
import 'package:crippled_toe/features/portfolio/domain/live_prices.dart';
import 'package:crippled_toe/features/portfolio/presentation/portfolio_providers.dart';
import 'package:crippled_toe/features/portfolio/presentation/portfolio_screen.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:suite_ui/suite_ui.dart';

import '../../support/fake_live_prices.dart';
import '../../support/pick_overrides.dart';

Future<void> pumpScreen(
  WidgetTester tester,
  SamplePortfolioRepository repository, {
  Size size = const Size(390, 844),
  LivePriceSource? livePrices,
  bool recommendations = true,
}) async {
  tester.view.physicalSize = size;
  tester.view.devicePixelRatio = 1;
  addTearDown(tester.view.reset);
  await tester.pumpWidget(
    ProviderScope(
      overrides: [
        portfolioRepositoryProvider.overrideWithValue(repository),
        livePriceSourceProvider.overrideWithValue(livePrices ?? FakeLivePriceSource()),
        newsRepositoryProvider.overrideWithValue(SampleNewsRepository()),
        ...pickOverrides(recommendations: recommendations),
      ],
      child: MaterialApp(theme: SuiteTheme.cyber(), home: const PortfolioScreen()),
    ),
  );
  await tester.pumpAndSettle();
}

void main() {
  testWidgets('more than six rows scroll inside the height of six', (tester) async {
    final many = Portfolio(
      holdings: [
        for (var i = 0; i < 8; i++)
          Holding(symbol: 'C$i', name: 'Coin $i', amount: 1, priceEur: 100.0 - i),
      ],
      cashEur: 10,
      exchanges: SamplePortfolios.full.exchanges,
    );
    await pumpScreen(tester, SamplePortfolioRepository(many), size: const Size(1440, 2400));

    final list = find.byType(MaxRowsList);
    final scroller = find.descendant(of: list, matching: find.byType(SingleChildScrollView));
    expect(scroller, findsOneWidget);
    final listBottom = tester.getBottomLeft(list).dy;
    Finder row(String name) => find.descendant(of: list, matching: find.text(name));
    expect(tester.getBottomLeft(row('Coin 5')).dy, lessThan(listBottom));
    expect(tester.getTopLeft(row('Coin 6')).dy, greaterThan(listBottom));

    await tester.drag(scroller, const Offset(0, -500));
    await tester.pumpAndSettle();
    expect(find.text('Euro cash').hitTestable(), findsOneWidget);
  });

  testWidgets('the six rows are measured again when the window is resized', (tester) async {
    Widget rows(double width) => MaterialApp(
      home: Align(
        alignment: Alignment.topLeft,
        child: SizedBox(
          width: width,
          // Wide rows are 20 high, narrow ones 40, like a coin row whose chart moves below it.
          child: LayoutBuilder(
            builder: (_, constraints) => MaxRowsList(
              maxVisible: 2,
              gap: 0,
              children: [
                for (var i = 0; i < 4; i++) SizedBox(height: constraints.maxWidth > 400 ? 20 : 40),
              ],
            ),
          ),
        ),
      ),
    );

    await tester.pumpWidget(rows(600));
    await tester.pumpAndSettle();
    expect(tester.getSize(find.byType(MaxRowsList)).height, 40);

    await tester.pumpWidget(rows(300));
    await tester.pumpAndSettle();
    expect(tester.getSize(find.byType(MaxRowsList)).height, 80);
  });

  testWidgets('six rows or fewer show without an inner scroll', (tester) async {
    await pumpScreen(
      tester,
      SamplePortfolioRepository(SamplePortfolios.full),
      size: const Size(1440, 2400),
    );

    expect(
      find.descendant(of: find.byType(MaxRowsList), matching: find.byType(SingleChildScrollView)),
      findsNothing,
    );
  });

  testWidgets('news on your coins sums up each coin and opens its news', (tester) async {
    await pumpScreen(
      tester,
      SamplePortfolioRepository(SamplePortfolios.full),
      size: const Size(1440, 2400),
    );

    expect(find.text('NEWS ON YOUR COINS'), findsOneWidget);
    for (final h in SamplePortfolios.holdings) {
      expect(find.byKey(Key('digest-${h.symbol}')), findsOneWidget);
    }
    final btc = find.byKey(const Key('digest-BTC'));
    expect(find.descendant(of: btc, matching: find.textContaining('POSITIVE')), findsOneWidget);

    await tester.tap(find.byKey(const Key('digest-open-BTC')));
    await tester.pumpAndSettle();
    expect(find.text('BITCOIN NEWS'), findsOneWidget);
  });

  testWidgets('the LIVE badge goes when the line drops and comes back with it', (tester) async {
    final live = FakeLivePriceSource();
    await pumpScreen(tester, SamplePortfolioRepository(SamplePortfolios.full), livePrices: live);

    live.send('SOL', 150);
    await tester.pump(livePriceRefresh);
    expect(find.byKey(const Key('live-badge')), findsOneWidget);

    live.drop();
    await tester.pumpAndSettle();
    expect(find.byKey(const Key('live-badge')), findsNothing);

    live.send('SOL', 151);
    await tester.pump(livePriceRefresh);
    await tester.pump();
    expect(find.byKey(const Key('live-badge')), findsOneWidget);
  });

  testWidgets('live prices update the coin rows and show the LIVE badge', (tester) async {
    final live = FakeLivePriceSource();
    await pumpScreen(tester, SamplePortfolioRepository(SamplePortfolios.full), livePrices: live);

    expect(live.watched, {'BTC', 'ETH', 'SOL', 'KAS', 'XRP'});
    expect(find.byKey(const Key('live-badge')), findsNothing);
    expect(find.text('€1,839.83'), findsOneWidget); // 0.0221 BTC × €83,250

    live.send('BTC', 90000, change1dPercent: 10);
    await tester.pump(livePriceRefresh);

    expect(find.byKey(const Key('live-badge')), findsOneWidget);
    expect(find.text('€1,989.00'), findsOneWidget); // 0.0221 BTC × €90,000
    expect(find.text('▲ +10.0%'), findsOneWidget);
  });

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

  testWidgets('information-only: the empty wallet panel has no link to Picks', (tester) async {
    await pumpScreen(
      tester,
      SamplePortfolioRepository(SamplePortfolios.empty),
      recommendations: false,
    );

    expect(find.byKey(const Key('empty-wallet')), findsOneWidget);
    expect(find.text('See where to start'), findsNothing);
  });

  testWidgets('cash only: total and ready-to-invest panel', (tester) async {
    await pumpScreen(tester, SamplePortfolioRepository(SamplePortfolios.cashOnly));

    expect(find.text('€150.00'), findsOneWidget);
    expect(find.text('€150.00 READY TO INVEST'), findsOneWidget);
  });

  Future<void> enterKey(WidgetTester tester, String apiKey) async {
    await tester.enterText(find.byKey(const Key('bitvavo-api-key')), apiKey);
    await tester.enterText(find.byKey(const Key('bitvavo-api-secret')), 'secret');
    await tester.pump();
  }

  Finder connectButton() => find.widgetWithText(FilledButton, 'Connect');

  testWidgets('no key yet: steps and a key form', (tester) async {
    await pumpScreen(tester, SamplePortfolioRepository(SamplePortfolios.notConfigured));

    expect(find.byKey(const Key('connect-bitvavo')), findsOneWidget);
    expect(find.textContaining('View access only'), findsOneWidget);
    expect(find.textContaining('Bitvavo · not connected'), findsOneWidget);
    expect(tester.widget<FilledButton>(connectButton()).onPressed, isNull);
  });

  testWidgets('entering a good key connects and shows the wallet', (tester) async {
    // Tall enough that the form and its button fit without scrolling.
    await pumpScreen(
      tester,
      SamplePortfolioRepository(SamplePortfolios.notConfigured),
      size: const Size(390, 1400),
    );

    await enterKey(tester, 'good');
    await tester.tap(connectButton());
    await tester.pumpAndSettle();

    expect(find.byKey(const Key('connect-bitvavo')), findsNothing);
    expect(find.byKey(const Key('empty-wallet')), findsOneWidget);
  });

  testWidgets('Kraken can be the first exchange, with its own steps and form', (tester) async {
    final repository = SamplePortfolioRepository(SamplePortfolios.notConfigured);
    await pumpScreen(tester, repository, size: const Size(390, 1400));
    await enterKey(tester, 'typed for Bitvavo');

    await tester.tap(find.byKey(const Key('pick-kraken')));
    await tester.pumpAndSettle();

    expect(find.byKey(const Key('connect-kraken')), findsOneWidget);
    expect(find.textContaining('Query Ledger Entries'), findsOneWidget);
    expect(find.text('typed for Bitvavo'), findsNothing);

    await tester.enterText(find.byKey(const Key('kraken-api-key')), 'good');
    await tester.enterText(find.byKey(const Key('kraken-api-secret')), 'secret');
    await tester.pump();
    await tester.tap(connectButton());
    await tester.pumpAndSettle();
    expect(repository.connectedIds, {'kraken'});
  });

  testWidgets('your own wallet can come first, without any exchange', (tester) async {
    final repository = SamplePortfolioRepository(SamplePortfolios.notConfigured);
    await pumpScreen(tester, repository, size: const Size(390, 1400));

    await tester.tap(find.byKey(const Key('pick-wallet')));
    await tester.pumpAndSettle();
    await tester.enterText(find.byKey(const Key('wallet-address')), 'bc1qaddress');
    await tester.pump();
    await tester.tap(find.widgetWithText(FilledButton, 'Add'));
    await tester.pumpAndSettle();

    expect(repository.walletAddresses.single.address, 'bc1qaddress');
    expect(find.byKey(const Key('add-wallet')), findsNothing);
    expect(find.byKey(const Key('coin-BTC')), findsOneWidget);
  });

  testWidgets('an exchange that is not connected is left out once another one is', (tester) async {
    await pumpScreen(tester, SamplePortfolioRepository(SamplePortfolios.full));

    expect(find.textContaining('Bitvavo · synced'), findsOneWidget);
    expect(find.textContaining('Kraken'), findsNothing);
  });

  testWidgets('a refused key shows why and stays on the form', (tester) async {
    // Tall enough that the form and its button fit without scrolling.
    await pumpScreen(
      tester,
      SamplePortfolioRepository(SamplePortfolios.notConfigured),
      size: const Size(390, 1400),
    );

    await enterKey(tester, 'bad');
    await tester.tap(connectButton());
    await tester.pumpAndSettle();

    expect(find.byKey(const Key('connect-bitvavo')), findsOneWidget);
    expect(find.textContaining('API Key must be of length 64.'), findsOneWidget);
  });

  testWidgets('the secret is hidden until shown', (tester) async {
    await pumpScreen(
      tester,
      SamplePortfolioRepository(SamplePortfolios.notConfigured),
      size: const Size(390, 1400),
    );

    EditableText secret() => tester.widget<EditableText>(
      find.descendant(
        of: find.byKey(const Key('bitvavo-api-secret')),
        matching: find.byType(EditableText),
      ),
    );
    expect(secret().obscureText, isTrue);
    await tester.tap(find.byTooltip('Show secret'));
    await tester.pump();
    expect(secret().obscureText, isFalse);
  });

  testWidgets('rejected key: error panel with Bitvavo\'s message and a new-key form', (
    tester,
  ) async {
    await pumpScreen(tester, SamplePortfolioRepository(SamplePortfolios.keyRejected));

    expect(find.byKey(const Key('exchange-error-bitvavo')), findsOneWidget);
    expect(find.textContaining('No active API key found.'), findsOneWidget);
    expect(find.byKey(const Key('replace-bitvavo-key')), findsOneWidget);
    expect(find.text('ENTER A NEW KEY'), findsOneWidget);
    expect(find.textContaining('View access only'), findsNothing);
  });

  testWidgets('backend down: message with hint and retry', (tester) async {
    await pumpScreen(
      tester,
      SamplePortfolioRepository(
        null,
        const BackendUnavailableException("Can't reach the backend.", hint: 'Start it.'),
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
      }.map((p) => p.exchanges.first.state).toSet(),
      ExchangeState.values.toSet(),
    );
  });
}
