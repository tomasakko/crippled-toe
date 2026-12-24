import '../../../core/format/money.dart';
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

  /// Fits [SamplePortfolios.full] and the Starter rules: Bitcoin is over its 30%, Solana uses the room for small coins.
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
        _source('Decrypt', 'Solana network activity climbs to a yearly high', 1),
        _source('The Block', 'Big payment firm adds Solana support', 2),
        _source('YouTube · Coin Bureau', 'Why Solana is busy again', 3),
      ],
    ),
    Pick(
      symbol: 'BTC',
      name: 'Bitcoin',
      isHeld: true,
      action: PickAction.hold,
      isSteadyBuy: false,
      suggestedEur: 0,
      sentiment: Sentiment.positive,
      confidence: PickConfidence.medium,
      reason: 'Most coverage is upbeat, but one analyst expects the rally to cool off.',
      ruleNote:
          'Up to 20% of your €100 a month per pick, scaled by confidence. '
          'You already have about your max of 30% in BTC.',
      counterpoint: 'The good news may already be in the price.',
      sources: [
        _source('CoinDesk', 'Big payment firm adds Bitcoin support', 1),
        _source('Bloomberg.com', 'Analysts say the Bitcoin rally may cool off', 2),
      ],
      goodNews: const [NewsPoint(point: '[Sample] Bitcoin network use is at a yearly high.')],
      badNews: const [NewsPoint(point: '[Sample] The rally may cool off.')],
    ),
    Pick(
      symbol: 'ETH',
      name: 'Ethereum',
      isHeld: true,
      action: PickAction.buy,
      isSteadyBuy: true,
      suggestedEur: 40,
      sentiment: Sentiment.positive,
      confidence: PickConfidence.medium,
      reason: 'Coverage is upbeat, with more use of the network.',
      ruleNote: 'Steady buying: €10 every week (€40 this month), whatever the news.',
      counterpoint: 'The good news may already be in the price.',
      sources: [_source('Decrypt', 'Ethereum network activity climbs to a yearly high', 1)],
    ),
    _cardanoIdea(
      action: PickAction.hold,
      suggestedEur: 0,
      limitNote: ' Limited by the 20% of your budget for small coins. That is below your smallest buy of €10.',
    ),
  ];

  /// A coin to start with, for when the small-coin budget has room.
  static final newIdea = _cardanoIdea(action: PickAction.buy, suggestedEur: 10);

  /// A small buy on mixed news, with the good and the bad side.
  static final mixedNews = Pick(
    symbol: 'SOL',
    name: 'Solana',
    isHeld: true,
    action: PickAction.buy,
    isSteadyBuy: false,
    suggestedEur: 10,
    sentiment: Sentiment.mixed,
    confidence: PickConfidence.low,
    reason: 'Network use is growing, but an outage worries some analysts.',
    ruleNote: 'Mixed news: at most your smallest buy of €10.',
    counterpoint: 'Another outage could undo the gains.',
    sources: [_source('Decrypt', 'Solana recovers after a short outage', 1)],
    goodNews: const [NewsPoint(point: '[Sample] Solana network use is growing.')],
    badNews: const [NewsPoint(point: '[Sample] An outage stopped the network for an hour.')],
  );

  static Pick _cardanoIdea({
    required PickAction action,
    required double suggestedEur,
    String limitNote = '',
  }) => Pick(
    symbol: 'ADA',
    name: 'Cardano',
    isHeld: false,
    action: action,
    isSteadyBuy: false,
    suggestedEur: suggestedEur,
    sentiment: Sentiment.positive,
    confidence: PickConfidence.low,
    reason: 'Mildly positive news, and it would spread your money over more coins.',
    ruleNote: 'Up to 20% of your €100 a month per pick, scaled by confidence.$limitNote',
    counterpoint: 'The signal is weak, based on only 1 article.',
    sources: [_source('Decrypt', 'Cardano upgrade goes live', 1)],
  );

  /// Marked as a sample and linked to example.com: these outlets never wrote this.
  static PickSource _source(String outlet, String headline, int number) => PickSource(
    title: '[Sample] $headline',
    source: outlet,
    url: Uri.https('example.com', '/news/$number'),
  );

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
    final suggestedEur = shown.fold(0.0, (sum, p) => sum + p.suggestedEur);
    final cashEur = SamplePortfolios.full.cashEur;
    return PicksResult(
      madeAt: DateTime(2026, 12, 20, 9),
      rules: rules,
      isRulesSet: _rules != null,
      suggestedTotalEur: suggestedEur,
      spentThisPeriodEur: sampleSpentEur,
      budgetLeftEur: rules.hasBudget ? rules.budgetEur - sampleSpentEur : null,
      cashEur: cashEur,
      picks: shown,
      warnings: [
        if (suggestedEur > cashEur)
          'These picks add up to ${formatEur(suggestedEur)} and you have ${formatEur(cashEur)} in cash: '
              'deposit ${formatEur(suggestedEur - cashEur)} to follow them all.',
      ],
    );
  }

  @override
  Future<List<PickScore>> fetchScores() async => const [
    PickScore(days: 7, judged: 12, right: 7, buysChangePercent: 2.1, basketChangePercent: 1.4),
    PickScore(days: 30, judged: 0, right: 0),
  ];
}
