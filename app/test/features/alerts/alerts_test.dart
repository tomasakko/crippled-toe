import 'dart:async';
import 'dart:convert';

import 'package:crippled_toe/core/api/backend_client.dart';
import 'package:crippled_toe/features/alerts/data/api_alerts_repository.dart';
import 'package:crippled_toe/features/alerts/data/sample_alerts.dart';
import 'package:crippled_toe/features/alerts/domain/price_alert.dart';
import 'package:crippled_toe/features/alerts/presentation/alert_listener.dart';
import 'package:crippled_toe/features/alerts/presentation/alerts_screen.dart';
import 'package:crippled_toe/features/alerts/presentation/widgets/alert_tile.dart';
import 'package:crippled_toe/features/portfolio/data/sample_portfolios.dart';
import 'package:crippled_toe/features/portfolio/presentation/portfolio_providers.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';
import 'package:material_ui/material_ui.dart';
import 'package:suite_ui/suite_ui.dart';

import '../../support/alert_overrides.dart';
import '../../support/fake_live_prices.dart';

/// Refuses every new alert with [reason].
class RefusingAlertsRepository extends SampleAlertsRepository {
  RefusingAlertsRepository(this.reason);

  final String reason;

  @override
  Future<PriceAlert> createAlert({
    required String symbol,
    required AlertDirection direction,
    required double targetEur,
  }) async => throw AlertRequestException(reason);
}

/// Can't delete anything, like a backend that just went away.
class UndeletableAlertsRepository extends SampleAlertsRepository {
  @override
  Future<void> deleteAlert(String id) async =>
      throw const AlertRequestException("Couldn't delete the alert (HTTP 500).");
}

Future<FakeLivePriceSource> pumpAlerts(
  WidgetTester tester, {
  AlertsRepository? repository,
  Stream<PriceAlert>? fired,
  Size size = const Size(390, 844),
}) async {
  tester.view.physicalSize = size;
  tester.view.devicePixelRatio = 1;
  addTearDown(tester.view.reset);
  final prices = FakeLivePriceSource();
  await tester.pumpWidget(
    ProviderScope(
      overrides: [
        portfolioRepositoryProvider.overrideWithValue(
          SamplePortfolioRepository(SamplePortfolios.full),
        ),
        livePriceSourceProvider.overrideWithValue(prices),
        ...alertOverrides(repository: repository, fired: fired),
      ],
      child: MaterialApp(
        theme: SuiteTheme.cyber(),
        builder: (context, child) => AlertListener(child: child!),
        home: const AlertsScreen(),
      ),
    ),
  );
  await tester.pumpAndSettle();
  return prices;
}

/// Tall enough that the whole form fits without scrolling.
const _tallPhone = Size(390, 1800);

void main() {
  test('parsePriceAlert reads the backend JSON', () {
    final alert = parsePriceAlert({
      'id': 'a1',
      'symbol': 'ADA',
      'direction': 'below',
      'targetEur': 0.42,
      'enabled': false,
      'createdAt': '2026-12-18T10:00:00+00:00',
      'triggeredAt': '2026-12-19T09:00:00+00:00',
      'triggeredPriceEur': 0.419,
    });

    expect(alert.direction, AlertDirection.below);
    expect(alert.isEnabled, isFalse);
    expect(alert.hasTriggered, isTrue);
    expect(alert.triggeredPriceEur, 0.419);
    expect(firedAlertText(alert), 'ADA is below €0.4200 (now €0.4190)');
  });

  test('a tile says how far the price is, or when the alert fired', () {
    final armed = SampleAlertsRepository.sampleAlerts.first; // SOL above €160
    expect(
      AlertTile(alert: armed, nowEur: 150, onSwitch: (_) {}, onDelete: () async {}).statusText,
      'Now €150.00 · 6.7% away',
    );
    expect(
      AlertTile(alert: armed, nowEur: null, onSwitch: (_) {}, onDelete: () async {}).statusText,
      'Waiting for the price',
    );

    final fired = SampleAlertsRepository.sampleAlerts.last;
    final tile = AlertTile(
      alert: fired,
      nowEur: 1,
      onSwitch: (_) {},
      onDelete: () async {},
      now: DateTime(2026, 12, 20, 14, 5),
    );
    expect(tile.statusText, 'Hit 2 days ago at €0.4190');
  });

  testWidgets('lists active and triggered alerts with live distance', (tester) async {
    final prices = await pumpAlerts(tester);

    expect(find.text('ACTIVE (3)'), findsOneWidget);
    expect(find.text('▲ Above €160.00'), findsOneWidget);
    prices.send('SOL', 150);
    await tester.pump(livePriceRefresh);
    expect(find.text('Now €150.00 · 6.7% away'), findsOneWidget);

    await tester.tap(find.byKey(const Key('tab-triggered')));
    await tester.pumpAndSettle();
    expect(find.text('▼ Below €0.4200'), findsOneWidget);
  });

  testWidgets('switching a triggered alert on re-arms it', (tester) async {
    await pumpAlerts(tester);
    await tester.tap(find.byKey(const Key('tab-triggered')));
    await tester.pumpAndSettle();

    await tester.tap(find.byKey(const Key('switch-4')));
    await tester.pumpAndSettle();

    expect(find.text('TRIGGERED (0)'), findsOneWidget);
    expect(find.text('ACTIVE (4)'), findsOneWidget);
  });

  testWidgets('swiping deletes an alert', (tester) async {
    await pumpAlerts(tester);

    await tester.fling(find.byKey(const Key('alert-1')), const Offset(-300, 0), 1000);
    await tester.pumpAndSettle();

    expect(find.byKey(const Key('alert-1')), findsNothing);
    expect(find.text('ACTIVE (2)'), findsOneWidget);
  });

  testWidgets('an alert that could not be deleted comes back, with the reason', (tester) async {
    await pumpAlerts(tester, repository: UndeletableAlertsRepository());

    await tester.fling(find.byKey(const Key('alert-1')), const Offset(-300, 0), 1000);
    await tester.pumpAndSettle();

    expect(find.text('▲ Above €160.00').hitTestable(), findsOneWidget);
    expect(find.text("Couldn't delete the alert (HTTP 500)."), findsOneWidget);
  });

  test('a refused switch gives the reason from the backend', () async {
    final repository = ApiAlertsRepository(
      BackendClient(
        baseUrl: Uri.parse('http://localhost:5080'),
        client: MockClient(
          (_) async => http.Response(jsonEncode({'detail': 'SOL is already above it.'}), 400),
        ),
      ),
    );

    await expectLater(
      repository.switchAlert('1', isEnabled: true),
      throwsA(
        isA<AlertRequestException>().having(
          (e) => e.message,
          'message',
          'SOL is already above it.',
        ),
      ),
    );
  });

  testWidgets('a new alert is saved and listed', (tester) async {
    await pumpAlerts(tester, size: _tallPhone);

    await tester.tap(find.byKey(const Key('coin-XRP')));
    await tester.tap(find.byKey(const Key('direction-below')));
    await tester.enterText(find.byKey(const Key('alert-price')), '1,95');
    await tester.tap(find.byKey(const Key('save-alert')));
    await tester.pumpAndSettle();

    expect(find.text('ACTIVE (4)'), findsOneWidget);
    expect(find.text('▼ Below €1.95'), findsOneWidget);
  });

  testWidgets('a refused alert shows the reason and a bad price is caught first', (tester) async {
    await pumpAlerts(
      tester,
      repository: RefusingAlertsRepository('SOL is already above €100.'),
      size: _tallPhone,
    );

    await tester.tap(find.byKey(const Key('save-alert')));
    await tester.pumpAndSettle();
    expect(find.text('Enter a price in euros, e.g. 160 or 0.42.'), findsOneWidget);

    await tester.enterText(find.byKey(const Key('alert-price')), '100');
    await tester.tap(find.byKey(const Key('save-alert')));
    await tester.pumpAndSettle();
    expect(find.text('SOL is already above €100.'), findsOneWidget);
  });

  testWidgets('desktop puts the form beside the list', (tester) async {
    await pumpAlerts(tester, size: const Size(1440, 900));

    final list = tester.getTopLeft(find.byKey(const Key('tab-active')));
    final form = tester.getTopLeft(find.text('NEW ALERT'));
    expect(form.dx, greaterThan(list.dx));
    expect(form.dy, lessThan(300));
  });

  testWidgets('an alert that fires while the app is open shows at once', (tester) async {
    final fired = StreamController<PriceAlert>();
    addTearDown(fired.close);
    await pumpAlerts(tester, fired: fired.stream);
    final sol = SampleAlertsRepository.sampleAlerts.first;

    fired.add(
      PriceAlert(
        id: sol.id,
        symbol: sol.symbol,
        direction: sol.direction,
        targetEur: sol.targetEur,
        isEnabled: false,
        createdAt: sol.createdAt,
        triggeredAt: DateTime.now(),
        triggeredPriceEur: 161.5,
      ),
    );
    await tester.pump();
    await tester.pump();

    expect(find.text('SOL is above €160.00 (now €161.50)'), findsOneWidget);
    expect(find.text('TRIGGERED (2)'), findsOneWidget);
    await tester.pumpAndSettle(const Duration(seconds: 10));
  });
}
