import 'package:crippled_toe/features/portfolio/data/sample_portfolios.dart';
import 'package:crippled_toe/features/portfolio/presentation/portfolio_providers.dart';
import 'package:crippled_toe/features/settings/presentation/widgets/wallets_panel.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:suite_ui/suite_ui.dart';

void main() {
  testWidgets('an address is added and removed again; a secret or bad one is refused', (
    tester,
  ) async {
    tester.view.physicalSize = const Size(390, 1400);
    tester.view.devicePixelRatio = 1;
    addTearDown(tester.view.reset);
    final repository = SamplePortfolioRepository();
    await tester.pumpWidget(
      ProviderScope(
        overrides: [portfolioRepositoryProvider.overrideWithValue(repository)],
        child: MaterialApp(
          theme: SuiteTheme.cyber(),
          home: const Scaffold(body: SingleChildScrollView(child: WalletsPanel())),
        ),
      ),
    );
    await tester.pumpAndSettle();

    Future<void> submit(String address) async {
      await tester.enterText(find.byKey(const Key('wallet-address')), address);
      await tester.pump();
      await tester.tap(find.widgetWithText(FilledButton, 'Add'));
      await tester.pumpAndSettle();
    }

    await tester.tap(find.byKey(const Key('add-wallet-button')));
    await tester.pumpAndSettle();
    await submit('abandon ability able about');
    expect(find.textContaining('recovery phrase'), findsOneWidget);
    expect(find.text('abandon ability able about'), findsNothing);
    expect(repository.walletAddresses, isEmpty);

    await submit('bad');
    expect(find.text('This is not an address.'), findsOneWidget);

    await tester.enterText(find.byKey(const Key('wallet-name')), 'Ledger');
    await submit('bc1qar0srrr7xfkvy5l643lydnw9re59gtzzwf5mdq');
    expect(find.byKey(const Key('add-wallet')), findsNothing);
    expect(find.text('Ledger'), findsOneWidget);
    expect(find.text('0.05 BTC · bc1qar…wf5mdq'), findsOneWidget);

    await tester.tap(find.byTooltip('Remove Ledger'));
    await tester.pumpAndSettle();
    expect(find.text('Ledger'), findsNothing);
  });
}
