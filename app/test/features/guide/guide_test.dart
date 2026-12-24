import 'package:crippled_toe/features/alerts/presentation/alerts_guide.dart';
import 'package:crippled_toe/features/guide/data/guide_store.dart';
import 'package:crippled_toe/features/guide/domain/guide.dart';
import 'package:crippled_toe/features/guide/presentation/app_guide.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:shared_preferences/shared_preferences.dart';

import '../../support/pump_app.dart';

const _phone = Size(390, 844);
const _smallPhone = Size(320, 568);
const _desktop = Size(1440, 900);

Future<void> tapKey(WidgetTester tester, String key) async {
  await tester.ensureVisible(find.byKey(Key(key)));
  await tester.pumpAndSettle();
  await tester.tap(find.byKey(Key(key)));
  await tester.pumpAndSettle();
}

Future<void> openTab(WidgetTester tester, String label) async {
  await tester.tap(find.text(label));
  await tester.pumpAndSettle();
}

void main() {
  test('the store remembers each guide on its own', () async {
    TestWidgetsFlutterBinding.ensureInitialized();
    SharedPreferences.setMockInitialValues({});
    final store = GuideStore();

    expect(await store.hasSeen(Guide.app), isFalse);
    await store.markSeen(Guide.app);

    expect(await store.hasSeen(Guide.app), isTrue);
    expect(await store.hasSeen(Guide.alerts), isFalse);
  });

  testWidgets('the first start opens the tour, which walks through every tab', (tester) async {
    await pumpApp(tester, _phone, seenGuides: const {});

    for (final title in ['Welcome!', 'Portfolio:', 'Picks:', 'Alerts:', 'Settings:']) {
      expect(find.textContaining(title), findsOneWidget);
      await tapKey(tester, 'guide-next');
    }

    expect(find.byType(AppGuide), findsNothing);
    expect(find.byType(AlertsGuide), findsNothing);
  });

  testWidgets('information-only: the tour leaves Picks out', (tester) async {
    await pumpApp(tester, _phone, seenGuides: const {}, recommendations: false);

    expect(find.text('Step 1 of 4'), findsOneWidget);
    await tapKey(tester, 'guide-next');
    await tapKey(tester, 'guide-next');
    expect(find.textContaining('Alerts:'), findsOneWidget);
  });

  testWidgets('a skipped tour stays away', (tester) async {
    await pumpApp(tester, _phone, seenGuides: const {Guide.alerts});
    await tapKey(tester, 'guide-skip');

    await openTab(tester, 'Alerts');
    await openTab(tester, 'Portfolio');

    expect(find.byType(AppGuide), findsNothing);
  });

  testWidgets('the first visit to Alerts opens its guide, once', (tester) async {
    await pumpApp(tester, _phone, seenGuides: const {Guide.app});
    expect(find.byType(AlertsGuide), findsNothing);

    await openTab(tester, 'Alerts');
    expect(find.text('SOL is above €160.00 (now €161.50)'), findsOneWidget);
    await tapKey(tester, 'guide-skip');

    await openTab(tester, 'Portfolio');
    await openTab(tester, 'Alerts');
    expect(find.byType(AlertsGuide), findsNothing);
  });

  for (final (name, size) in [
    ('phone', _phone),
    ('small phone', _smallPhone),
    ('desktop', _desktop),
  ]) {
    testWidgets('$name: the alerts guide makes a real alert', (tester) async {
      await pumpApp(tester, size, seenGuides: const {Guide.app});
      await openTab(tester, 'Alerts');
      await tapKey(tester, 'guide-next');
      await tapKey(tester, 'guide-next');

      Finder inGuide(String key) =>
          find.descendant(of: find.byType(AlertsGuide), matching: find.byKey(Key(key)));
      await tester.ensureVisible(inGuide('alert-price'));
      await tester.enterText(inGuide('alert-price'), '200');
      await tester.ensureVisible(inGuide('save-alert'));
      await tester.pumpAndSettle();
      await tester.tap(inGuide('save-alert'));
      await tester.pumpAndSettle();

      expect(find.text('Your alert is on'), findsOneWidget);
      await tapKey(tester, 'guide-next');
      expect(find.byType(AlertsGuide), findsNothing);
      expect(find.text('ACTIVE (4)'), findsOneWidget);
    });
  }

  testWidgets('the form stays reachable above the keyboard', (tester) async {
    await pumpApp(tester, _phone, seenGuides: const {Guide.app});
    await openTab(tester, 'Alerts');
    await tapKey(tester, 'guide-next');
    await tapKey(tester, 'guide-next');

    const keyboardHeight = 320.0;
    tester.view.viewInsets = const FakeViewPadding(bottom: keyboardHeight);
    await tester.pumpAndSettle();

    final button = tester.getRect(find.byKey(const Key('guide-next')));
    expect(button.bottom, lessThanOrEqualTo(_phone.height - keyboardHeight));
  });

  testWidgets('both guides open again from Settings and the help button', (tester) async {
    await pumpApp(tester, _desktop);
    await openTab(tester, 'Alerts');
    await tester.tap(find.byTooltip('How alerts work'));
    await tester.pumpAndSettle();
    expect(find.byType(AlertsGuide), findsOneWidget);
    await tapKey(tester, 'guide-skip');

    await openTab(tester, 'Settings');
    await tester.scrollUntilVisible(
      find.byKey(const Key('open-app-guide')),
      200,
      scrollable: find.byType(Scrollable).last,
    );
    await tapKey(tester, 'open-app-guide');
    expect(find.byType(AppGuide), findsOneWidget);
    await tapKey(tester, 'guide-skip');
    await tapKey(tester, 'open-alerts-guide');
    expect(find.byType(AlertsGuide), findsOneWidget);
  });
}
