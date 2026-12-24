import 'dart:async';

import 'package:crippled_toe/core/router/app_router.dart';
import 'package:crippled_toe/features/picks/presentation/picks_screen.dart';
import 'package:crippled_toe/features/portfolio/presentation/portfolio_screen.dart';
import 'package:crippled_toe/features/portfolio/presentation/trade_year_sheet.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../support/pump_app.dart';

void main() {
  const barSize = 48.0;
  const phone = Size(390, 844);
  const barBelow = FakeViewPadding(bottom: barSize);

  testWidgets('buys and sells end above the Android navigation buttons', (tester) async {
    await pumpApp(tester, phone, systemBars: barBelow);
    unawaited(showTradeYear(tester.element(find.byType(PortfolioScreen))));
    await tester.pumpAndSettle();

    expect(tester.getRect(find.byType(TradeYearSheet)).bottom, phone.height - barSize);
  });

  testWidgets('money rules setup keeps its buttons above the navigation buttons', (tester) async {
    await pumpApp(tester, phone, systemBars: barBelow);
    GoRouter.of(tester.element(find.byType(PortfolioScreen))).go(AppRoutes.setup);
    await tester.pumpAndSettle();

    final skip = tester.getRect(find.byKey(const Key('setup-skip')));
    expect(skip.bottom, lessThanOrEqualTo(phone.height - barSize));
  });

  testWidgets('a turned phone keeps the tabs beside the navigation buttons', (tester) async {
    for (final turned in const [Size(800, 390), Size(900, 390)]) {
      await pumpApp(tester, turned, systemBars: const FakeViewPadding(right: barSize));
      expect(tester.getRect(find.byType(PortfolioScreen)).right, turned.width - barSize);
    }
  });

  testWidgets('a wide screen ends above the navigation buttons', (tester) async {
    const tablet = Size(1280, 800);
    await pumpApp(tester, tablet, systemBars: barBelow);
    await tester.tap(find.text('Picks'));
    await tester.pumpAndSettle();
    expect(tester.getRect(find.byType(PicksScreen)).bottom, tablet.height - barSize);
  });
}
