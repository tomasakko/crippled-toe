import '../../news/domain/coin_news.dart';
import '../../portfolio/data/sample_portfolios.dart';
import '../domain/money_rules.dart';
import '../domain/pick.dart';

/// What the sample wallet bought this month.
const sampleSpentEur = 40.0;

/// Rules and picks kept in memory, for demo mode, Widgetbook and tests.
class SamplePicksRepository implements PicksRepository {
  SamplePicksRepository({this._rules, this.picks});

  /// The backend's Starter and Risk taker presets, copied for offline use.
  static const starter = MoneyRules(
    profile: RulesProfile.starter,
    budgetPeriod: BudgetPeriod.month,
    budgetEur: 100,
    bigCoinSharePercent: 80,
    maxPerCoinPercent: 30,
    minBuyEur: 10,
    isSteadyBuying: true,
    steadyBuyingFrequency: BuyFrequency.week,
    hasCoolDown: true,
    coolDownJumpPercent: 15,
    maxPerPickPercent: 20,
  );

  static const riskTaker = MoneyRules(
    profile: RulesProfile.riskTaker,
    budgetPeriod: BudgetPeriod.month,
    budgetEur: 500,
    bigCoinSharePercent: 40,
    maxPerCoinPercent: 60,
    minBuyEur: 50,
    isSteadyBuying: false,
    steadyBuyingFrequency: BuyFrequency.week,
    hasCoolDown: false,
    coolDownJumpPercent: 25,
    maxPerPickPercent: 100,
  );

  static final samplePicks = [
    Pick(
      symbol: 'SOL',
      name: 'Solana',
      isHeld: true,
      action: PickAction.buy,
      isSteadyBuy: false,
      suggestedEur: 20,
      sentiment: Sentiment.positive,
      confidence: PickConfidence.high,
      reason: 'Three recent articles report growing network use and a new payments partner.',
      ruleNote: 'Up to 20% of your €100 a month per pick, scaled by confidence.',
      counterpoint: 'The price already rose 9% this week.',
      sources: [
        PickSource(
          title: 'Solana network activity hits a yearly high',
          source: 'Decrypt',
          url: Uri.parse('https://decrypt.co/'),
        ),
        PickSource(
          title: 'Payments firm picks Solana for settlements',
          source: 'The Block',
          url: Uri.parse('https://www.theblock.co/'),
        ),
        PickSource(
          title: 'Why Solana is busy again',
          source: 'YouTube · Coin Bureau',
          url: Uri.parse('https://www.youtube.com/'),
        ),
      ],
    ),
    const Pick(
      symbol: 'ADA',
      name: 'Cardano',
      isHeld: true,
      action: PickAction.hold,
      isSteadyBuy: false,
      suggestedEur: 0,
      sentiment: Sentiment.negative,
      confidence: PickConfidence.low,
      reason: 'Coverage is mostly negative after a delayed upgrade.',
      ruleNote: 'Your rules say not to add while the news is negative.',
      counterpoint: 'One long-term analyst calls the dip a buying chance.',
      sources: [],
    ),
    const Pick(
      symbol: 'BTC',
      name: 'Bitcoin',
      isHeld: false,
      action: PickAction.buy,
      isSteadyBuy: true,
      suggestedEur: 30,
      sentiment: Sentiment.mixed,
      confidence: PickConfidence.medium,
      reason: 'ETF flows are mixed; analysts disagree on the next month.',
      ruleNote: 'Steady buying: €10 every week (€40 this month), whatever the news. Kept under your max of 30% in one coin.',
      counterpoint: 'No clear signal either way.',
      sources: [],
      goodNews: [NewsPoint(point: '[Sample] Big funds kept buying this week.')],
      badNews: [NewsPoint(point: '[Sample] ETF outflows hit a two-month high.')],
    ),
    const Pick(
      symbol: 'XRP',
      name: 'XRP',
      isHeld: false,
      action: PickAction.buy,
      isSteadyBuy: false,
      suggestedEur: 10,
      sentiment: Sentiment.positive,
      confidence: PickConfidence.low,
      reason: 'Mildly positive news, and it would spread your money over more coins.',
      ruleNote: 'Up to 20% of your €100 a month per pick, scaled by confidence.',
      counterpoint: 'The signal is weak, based on only 2 articles.',
      sources: [],
    ),
  ];

  MoneyRules? _rules;
  final List<Pick>? picks;

  @override
  Future<RulesView> fetchRules() async => RulesView(
    rules: _rules ?? starter,
    isSet: _rules != null,
    starter: starter,
    riskTaker: riskTaker,
  );

  @override
  Future<RulesView> saveRules(MoneyRules rules) async {
    _rules = rules;
    return fetchRules();
  }

  @override
  Future<PicksResult> fetchPicks() async {
    final shown = picks ?? samplePicks;
    final rules = _rules ?? starter;
    return PicksResult(
      madeAt: DateTime(2026, 12, 20, 9),
      rules: rules,
      isRulesSet: _rules != null,
      suggestedTotalEur: shown.fold(0, (sum, p) => sum + p.suggestedEur),
      spentThisPeriodEur: sampleSpentEur,
      budgetLeftEur: rules.hasBudget ? rules.budgetEur - sampleSpentEur : null,
      cashEur: SamplePortfolios.full.cashEur,
      picks: shown,
      warnings: const [],
    );
  }

  @override
  Future<List<PickScore>> fetchScores() async => const [
    PickScore(days: 7, judged: 12, right: 7, buysChangePercent: 2.1, basketChangePercent: 1.4),
    PickScore(days: 30, judged: 0, right: 0),
  ];
}
