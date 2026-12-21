import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';

import 'support/pump_app.dart';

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

  testWidgets('information-only: no Picks tab or money rules', (tester) async {
    await pumpApp(tester, const Size(390, 844), recommendations: false);

    expect(find.text('Picks'), findsNothing);
    for (final (tab, title) in [
      ('Alerts', 'ALERTS'),
      ('Settings', 'SETTINGS'),
      ('Portfolio', 'PORTFOLIO'),
    ]) {
      await tester.tap(find.text(tab));
      await tester.pumpAndSettle();
      expect(find.text(title), findsOneWidget, reason: 'after tapping $tab');
    }

    await tester.tap(find.text('Settings'));
    await tester.pumpAndSettle();
    expect(find.textContaining('MONEY RULES'), findsNothing);
  });
}
