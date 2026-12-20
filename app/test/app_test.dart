import 'package:crippled_toe/app.dart';
import 'package:crippled_toe/features/portfolio/data/sample_portfolios.dart';
import 'package:crippled_toe/features/portfolio/presentation/portfolio_providers.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';

import 'support/alert_overrides.dart';
import 'support/fake_live_prices.dart';

Future<void> pumpApp(WidgetTester tester, Size size) async {
  tester.view.physicalSize = size;
  tester.view.devicePixelRatio = 1;
  addTearDown(tester.view.reset);
  await tester.pumpWidget(
    ProviderScope(
      overrides: [
        portfolioRepositoryProvider.overrideWithValue(SamplePortfolioRepository()),
        livePriceSourceProvider.overrideWithValue(FakeLivePriceSource()),
        ...alertOverrides(),
      ],
      child: const CrippledToeApp(),
    ),
  );
  await tester.pumpAndSettle();
}

void main() {
  testWidgets('phone: starts on Portfolio with the bottom nav', (tester) async {
    await pumpApp(tester, const Size(390, 844));

    expect(find.byKey(const Key('bottom-nav')), findsOneWidget);
    expect(find.byKey(const Key('side-nav')), findsNothing);
    expect(find.text('PORTFOLIO'), findsOneWidget);
    expect(find.text('Bitcoin'), findsOneWidget);
  });

  testWidgets('phone: tabs switch screens', (tester) async {
    await pumpApp(tester, const Size(390, 844));

    for (final (tab, title) in [
      ('Picks', 'PICKS'),
      ('Alerts', 'ALERTS'),
      ('Settings', 'SETTINGS'),
      ('Portfolio', 'PORTFOLIO'),
    ]) {
      await tester.tap(find.text(tab));
      await tester.pumpAndSettle();
      expect(find.text(title), findsOneWidget, reason: 'after tapping $tab');
    }
  });

  testWidgets('desktop: uses the side nav', (tester) async {
    await pumpApp(tester, const Size(1440, 900));

    expect(find.byKey(const Key('side-nav')), findsOneWidget);
    expect(find.byKey(const Key('bottom-nav')), findsNothing);

    await tester.tap(find.text('Alerts'));
    await tester.pumpAndSettle();
    expect(find.text('ALERTS'), findsOneWidget);
  });
}
