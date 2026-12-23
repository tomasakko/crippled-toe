import 'package:crippled_toe/features/portfolio/data/sample_portfolios.dart';
import 'package:crippled_toe/features/portfolio/presentation/portfolio_providers.dart';
import 'package:crippled_toe/features/settings/presentation/widgets/exchanges_panel.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:suite_ui/suite_ui.dart';

Future<SamplePortfolioRepository> pumpPanel(WidgetTester tester) async {
  tester.view.physicalSize = const Size(390, 1400);
  tester.view.devicePixelRatio = 1;
  addTearDown(tester.view.reset);
  final repository = SamplePortfolioRepository(SamplePortfolios.full);
  await tester.pumpWidget(
    ProviderScope(
      overrides: [portfolioRepositoryProvider.overrideWithValue(repository)],
      child: MaterialApp(
        theme: SuiteTheme.cyber(),
        home: const Scaffold(body: SingleChildScrollView(child: ExchangesPanel())),
      ),
    ),
  );
  await tester.pumpAndSettle();
  return repository;
}

void main() {
  testWidgets('Kraken is added next to a connected Bitvavo', (tester) async {
    final repository = await pumpPanel(tester);
    expect(find.text('Kraken · not connected'), findsOneWidget);
    expect(find.byKey(const Key('disconnect-button-kraken')), findsNothing);

    await tester.tap(find.byKey(const Key('connect-button-kraken')));
    await tester.pumpAndSettle();
    await tester.enterText(find.byKey(const Key('kraken-api-key')), 'good');
    await tester.enterText(find.byKey(const Key('kraken-api-secret')), 'secret');
    await tester.pump();
    await tester.tap(find.widgetWithText(FilledButton, 'Connect'));
    await tester.pumpAndSettle();

    expect(repository.connectedIds, {'kraken'});
    expect(find.byKey(const Key('connect-kraken')), findsNothing);
  });

  testWidgets('Coinbase asks for a key name and says which signature to choose', (tester) async {
    await pumpPanel(tester);

    await tester.tap(find.byKey(const Key('connect-button-coinbase')));
    await tester.pumpAndSettle();

    expect(find.text('API key name'), findsOneWidget);
    expect(find.textContaining('ECDSA'), findsOneWidget);
    expect(find.textContaining('tick only View'), findsOneWidget);
  });

  testWidgets('disconnecting asks first', (tester) async {
    final repository = await pumpPanel(tester);

    await tester.tap(find.byKey(const Key('disconnect-button-bitvavo')));
    await tester.pumpAndSettle();
    await tester.tap(find.text('Keep'));
    await tester.pumpAndSettle();
    expect(repository.portfolio, SamplePortfolios.full);

    await tester.tap(find.byKey(const Key('disconnect-button-bitvavo')));
    await tester.pumpAndSettle();
    await tester.tap(find.widgetWithText(FilledButton, 'Disconnect'));
    await tester.pumpAndSettle();
    expect(find.text('Bitvavo · not connected'), findsOneWidget);
  });
}
