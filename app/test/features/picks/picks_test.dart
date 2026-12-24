import 'package:crippled_toe/core/format/money.dart';
import 'package:crippled_toe/features/picks/data/api_picks_repository.dart';
import 'package:crippled_toe/features/picks/presentation/picks_screen.dart';
import 'package:crippled_toe/features/picks/data/sample_picks.dart';
import 'package:crippled_toe/features/picks/domain/money_rules.dart';
import 'package:crippled_toe/features/picks/domain/pick.dart';
import 'package:crippled_toe/features/picks/presentation/picks_providers.dart';
import 'package:crippled_toe/features/picks/presentation/rules_setup_screen.dart';
import 'package:crippled_toe/features/portfolio/data/sample_portfolios.dart';
import 'package:crippled_toe/features/portfolio/presentation/portfolio_providers.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:suite_ui/suite_ui.dart';

import '../../support/pump_app.dart';

const phone = Size(390, 1400);

Future<void> openTab(WidgetTester tester, String tab) async {
  await tester.tap(find.text(tab).last);
  await tester.pumpAndSettle();
}

/// Counts how often the picks are asked for.
class _CountingPicks extends SamplePicksRepository {
  int fetched = 0;

  @override
  Future<PicksResult> fetchPicks() {
    fetched++;
    return super.fetchPicks();
  }
}

void main() {
  test('a buy or deposit fetches the picks again, a refresh without changes does not', () async {
    final wallet = SamplePortfolioRepository(SamplePortfolios.full);
    final picks = _CountingPicks();
    final container = ProviderContainer(
      overrides: [
        portfolioRepositoryProvider.overrideWithValue(wallet),
        picksRepositoryProvider.overrideWithValue(picks),
      ],
    );
    addTearDown(container.dispose);

    await container.read(picksProvider.future);
    await container.read(portfolioProvider.future);
    expect(picks.fetched, 1);

    await container.refresh(portfolioProvider.future);
    await container.read(picksProvider.future);
    expect(picks.fetched, 1);

    wallet.portfolio = SamplePortfolios.cashOnly;
    await container.refresh(portfolioProvider.future);
    await container.read(picksProvider.future);
    expect(picks.fetched, 2);
  });

  testWidgets('Picks shows the budget, your coins and new ideas with amounts', (tester) async {
    await pumpApp(tester, phone);
    await openTab(tester, 'Picks');

    expect(find.text('BUDGET THIS MONTH'), findsOneWidget);
    expect(find.text('€60 suggested of €60 left'), findsOneWidget);
    expect(find.text('Bought €40 of €100 this month · €42.50 cash ready'), findsOneWidget);
    expect(find.text('FOR YOUR COINS'), findsOneWidget);
    expect(find.text('START WITH'), findsOneWidget);
    expect(find.text('▲ Add more'), findsOneWidget);
    expect(find.text('▼ Hold, don’t add'), findsOneWidget);
    expect(find.text('▲ Steady buy'), findsOneWidget);
    expect(find.text('● Not now'), findsOneWidget);
    expect(
      tester.widget<Text>(find.byKey(const Key('score-7'))).data,
      'After 7 days, 7 of 12 picks were right. The buys moved ▲ +2.1% on average; the same '
      'euros in Bitcoin and Ethereum moved ▲ +1.4%. Fees are not counted.',
    );
    expect(find.byKey(const Key('score-30')), findsNothing); // nothing to judge yet
  });

  testWidgets('a pick starts as a preview with the verdict; a tap opens and closes the news', (
    tester,
  ) async {
    await pumpApp(tester, phone);
    await openTab(tester, 'Picks');
    final amount = find.byKey(const Key('pick-amount-BTC'));
    final btc = find.byKey(const Key('pick-BTC'));
    final toggle = find.byKey(const Key('pick-toggle-BTC'));
    expect(amount, findsNothing);
    expect(find.textContaining('Counterpoint'), findsNothing);

    await tester.tap(toggle);
    await tester.pumpAndSettle();
    expect(tester.widget<Text>(amount).data, '€0');
    expect(find.descendant(of: btc, matching: find.text('▲ GOOD NEWS')), findsOneWidget);
    expect(find.descendant(of: btc, matching: find.text('▼ BAD NEWS')), findsOneWidget);
    expect(find.textContaining('Counterpoint'), findsOneWidget); // the other picks stay closed

    await tester.tap(toggle);
    await tester.pumpAndSettle();
    expect(amount, findsNothing);
  });

  testWidgets('the preview says when the news is mixed', (tester) async {
    await pumpApp(
      tester,
      phone,
      picks: SamplePicksRepository(picks: [SamplePicksRepository.mixedNews]),
    );
    await openTab(tester, 'Picks');
    expect(find.text('▲ Add more'), findsOneWidget);
    expect(find.text('● MIXED'), findsOneWidget);
  });

  test('scores without buys only say how many picks were right', () {
    final [week, month] = parsePickScores({
      'scores': [
        {
          'days': 7,
          'judged': 3,
          'right': 2,
          'buysChangePercent': null,
          'basketChangePercent': null,
        },
        {'days': 30, 'judged': 1, 'right': 0, 'buysChangePercent': -4, 'basketChangePercent': 1.5},
      ],
    });
    expect(describeScore(week), 'After 7 days, 2 of 3 picks were right.');
    expect((month.days, month.buysChangePercent, month.basketChangePercent), (30, -4.0, 1.5));
  });

  testWidgets('skipping setup saves the Starter rules and goes back to Picks', (tester) async {
    final repository = SamplePicksRepository();
    await pumpApp(tester, phone, picks: repository);
    await openTab(tester, 'Picks');

    await tester.tap(find.text('Set your money rules'));
    await tester.pumpAndSettle();
    expect(find.text('Let’s set your money rules.'), findsOneWidget);

    await tester.tap(find.byKey(const Key('setup-skip')));
    await tester.pumpAndSettle();
    expect(find.text('Your money rules'), findsOneWidget);

    await tester.tap(find.byKey(const Key('setup-next')));
    await tester.pumpAndSettle();

    expect(find.text('PICKS'), findsOneWidget);
    expect(find.byKey(const Key('set-rules')), findsNothing);
    expect((await repository.fetchRules()).rules, SamplePicksRepository.starter);
  });

  testWidgets('setup shows a budget of your own until you pick a preset', (tester) async {
    tester.view.physicalSize = const Size(390, 1200);
    tester.view.devicePixelRatio = 1;
    addTearDown(tester.view.reset);
    final own = SamplePicksRepository.starter.copyWith(
      profile: RulesProfile.custom,
      budgetEur: 1250,
    );
    await tester.pumpWidget(
      ProviderScope(
        child: MaterialApp(
          theme: SuiteTheme.cyber(),
          home: RulesSetupFlow(
            startStep: 2,
            view: RulesView(
              rules: own,
              isSet: true,
              starter: SamplePicksRepository.starter,
              riskTaker: SamplePicksRepository.riskTaker,
            ),
          ),
        ),
      ),
    );
    String ownAmount() =>
        tester.widget<TextField>(find.byKey(const Key('own-amount'))).controller!.text;
    expect(ownAmount(), '1250');

    await tester.enterText(find.byKey(const Key('own-amount')), '1,500');
    await tester.tap(find.byTooltip('Back'));
    await tester.pumpAndSettle();
    await tester.tap(find.byKey(const Key('profile-starter')));
    await tester.tap(find.byKey(const Key('setup-next')));
    await tester.pumpAndSettle();
    expect(ownAmount(), '');
  });

  testWidgets('changing a preset makes the rules custom', (tester) async {
    final repository = SamplePicksRepository();
    await pumpApp(tester, phone, picks: repository);
    await openTab(tester, 'Settings');
    expect(find.byKey(const Key('money-rules-panel')), findsOneWidget);
    expect(find.text('Not set yet: picks use the Starter rules.'), findsOneWidget);

    await tester.tap(find.byKey(const Key('change-rules')));
    await tester.pumpAndSettle();
    await tester.tap(find.byKey(const Key('setup-next'))); // Start
    await tester.pumpAndSettle();
    await tester.tap(find.byKey(const Key('profile-riskTaker')));
    await tester.pumpAndSettle();
    await tester.tap(find.byKey(const Key('setup-next')));
    await tester.pumpAndSettle();
    await tester.tap(find.text('€250'));
    await tester.pumpAndSettle();
    for (var step = 2; step <= 4; step++) {
      await tester.tap(find.byKey(const Key('setup-next')));
      await tester.pumpAndSettle();
    }
    expect(find.text('€250 / month'), findsOneWidget);
    await tester.tap(find.byKey(const Key('setup-next'))); // Save and go
    await tester.pumpAndSettle();

    final saved = (await repository.fetchRules()).rules;
    expect(
      saved,
      SamplePicksRepository.riskTaker.copyWith(profile: RulesProfile.custom, budgetEur: 250),
    );
    expect(find.text('Picks stay inside these rules.'), findsOneWidget);
  });

  test('rules survive a round trip through the backend JSON', () {
    const rules = SamplePicksRepository.riskTaker;
    expect(parseMoneyRules(moneyRulesToJson(rules)), rules);
  });

  test('a new coin held back by this month\'s limits reads "Not now"', () {
    final sol = SamplePicksRepository.samplePicks.firstWhere((p) => p.symbol == 'SOL');
    Pick idea({required bool isHeld}) => Pick(
      symbol: sol.symbol,
      name: sol.name,
      isHeld: isHeld,
      action: PickAction.hold,
      isSteadyBuy: false,
      suggestedEur: 0,
      sentiment: sol.sentiment,
      confidence: sol.confidence,
      reason: sol.reason,
      ruleNote: sol.ruleNote,
      counterpoint: sol.counterpoint,
      sources: sol.sources,
    );
    expect(idea(isHeld: false).actionLabel, 'Not now');
    expect(idea(isHeld: true).actionLabel, 'Hold, don’t add');
  });

  test('the sample picks fit the sample wallet and the Starter rules', () async {
    final wallet = SamplePortfolios.full;
    final held = {for (final h in wallet.holdings) h.symbol};
    final result = await SamplePicksRepository().fetchPicks();

    for (final pick in result.picks) {
      expect(pick.isHeld, held.contains(pick.symbol), reason: pick.symbol);
      expect(pick.sources.map((s) => s.title), everyElement(startsWith('[Sample]')));
    }
    expect(result.suggestedTotalEur, lessThanOrEqualTo(result.budgetLeftEur!));
    expect(result.warnings.single, contains('deposit €17.50'));
  });

  test('formatWholeEur rounds and groups thousands', () {
    expect(formatWholeEur(1250.4), '€1,250');
    expect(formatWholeEur(0), '€0');
  });
}
