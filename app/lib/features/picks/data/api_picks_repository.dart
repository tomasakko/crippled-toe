import 'dart:convert';

import '../../../core/api/backend_client.dart';
import '../../news/data/api_news_repository.dart';
import '../../news/domain/coin_news.dart';
import '../domain/money_rules.dart';
import '../domain/pick.dart';

/// Money rules and picks through `/api/rules` and `/api/picks`.
class ApiPicksRepository implements PicksRepository {
  ApiPicksRepository(this._backend);

  final BackendClient _backend;

  static const _rulesPath = '/api/rules';

  /// The first picks read every coin's news and asks the LLM, which can take a minute or two.
  static const picksTimeout = Duration(minutes: 3);

  @override
  Future<RulesView> fetchRules() async => parseRulesView(await _backend.getJson(_rulesPath));

  @override
  Future<RulesView> saveRules(MoneyRules rules) async {
    final response = await _backend.putJson(_rulesPath, moneyRulesToJson(rules));
    if (response.statusCode == 200) {
      return parseRulesView(jsonDecode(utf8.decode(response.bodyBytes)) as Map<String, dynamic>);
    }
    throw RulesRequestException(
      BackendClient.problemDetail(response) ??
          "The backend didn't save your rules (HTTP ${response.statusCode}).",
    );
  }

  @override
  Future<PicksResult> fetchPicks() async =>
      parsePicksResult(await _backend.getJson('/api/picks', timeout: picksTimeout));

  @override
  Future<List<PickScore>> fetchScores() async =>
      parsePickScores(await _backend.getJson('/api/picks/history'));
}

List<PickScore> parsePickScores(Map<String, dynamic> json) => [
  for (final score in (json['scores'] as List<dynamic>).cast<Map<String, dynamic>>())
    PickScore(
      days: score['days'] as int,
      judged: score['judged'] as int,
      right: score['right'] as int,
      buysChangePercent: (score['buysChangePercent'] as num?)?.toDouble(),
      basketChangePercent: (score['basketChangePercent'] as num?)?.toDouble(),
    ),
];

T _enum<T extends Enum>(List<T> values, Object? name, T fallback) =>
    values.firstWhere((v) => v.name == name, orElse: () => fallback);

double _number(Object? json) => (json as num).toDouble();

RulesView parseRulesView(Map<String, dynamic> json) => RulesView(
  rules: parseMoneyRules(json['rules'] as Map<String, dynamic>),
  isSet: json['isSet'] as bool,
  starter: parseMoneyRules(json['starter'] as Map<String, dynamic>),
  riskTaker: parseMoneyRules(json['riskTaker'] as Map<String, dynamic>),
);

MoneyRules parseMoneyRules(Map<String, dynamic> json) => MoneyRules(
  profile: _enum(RulesProfile.values, json['profile'], RulesProfile.custom),
  budgetPeriod: _enum(BudgetPeriod.values, json['budgetPeriod'], BudgetPeriod.month),
  budgetEur: _number(json['budgetEur']),
  bigCoinSharePercent: json['bigCoinSharePercent'] as int,
  maxPerCoinPercent: json['maxPerCoinPercent'] as int,
  minBuyEur: _number(json['minBuyEur']),
  isSteadyBuying: json['steadyBuying'] as bool,
  steadyBuyingFrequency: _enum(
    BuyFrequency.values,
    json['steadyBuyingFrequency'],
    BuyFrequency.week,
  ),
  hasCoolDown: json['coolDown'] as bool,
  coolDownJumpPercent: json['coolDownJumpPercent'] as int,
  maxPerPickPercent: json['maxPerPickPercent'] as int,
);

Map<String, Object> moneyRulesToJson(MoneyRules rules) => {
  'profile': rules.profile.name,
  'budgetPeriod': rules.budgetPeriod.name,
  'budgetEur': rules.budgetEur,
  'bigCoinSharePercent': rules.bigCoinSharePercent,
  'maxPerCoinPercent': rules.maxPerCoinPercent,
  'minBuyEur': rules.minBuyEur,
  'steadyBuying': rules.isSteadyBuying,
  'steadyBuyingFrequency': rules.steadyBuyingFrequency.name,
  'coolDown': rules.hasCoolDown,
  'coolDownJumpPercent': rules.coolDownJumpPercent,
  'maxPerPickPercent': rules.maxPerPickPercent,
};

PicksResult parsePicksResult(Map<String, dynamic> json) => PicksResult(
  madeAt: DateTime.parse(json['madeAt'] as String),
  rules: parseMoneyRules(json['rules'] as Map<String, dynamic>),
  isRulesSet: json['rulesSet'] as bool,
  suggestedTotalEur: _number(json['suggestedTotalEur']),
  spentThisPeriodEur: _number(json['spentThisPeriodEur']),
  budgetLeftEur: json['budgetLeftEur'] == null ? null : _number(json['budgetLeftEur']),
  cashEur: _number(json['cashEur']),
  picks: [for (final p in json['picks'] as List<dynamic>) _parsePick(p as Map<String, dynamic>)],
  warnings: [for (final w in json['warnings'] as List<dynamic>? ?? const []) w as String],
);

List<NewsPoint> _parsePoints(Object? json) => [
  for (final p in (json as List<dynamic>? ?? const []).cast<Map<String, dynamic>>())
    NewsPoint(
      point: p['point'] as String,
      url: switch ((p['source'] as Map<String, dynamic>?)?['url']) {
        final String url => switch (Uri.tryParse(url)) {
          final uri? when isWebLink(uri) => uri,
          _ => null,
        },
        _ => null,
      },
    ),
];

Pick _parsePick(Map<String, dynamic> json) => Pick(
  symbol: json['symbol'] as String,
  name: json['name'] as String,
  isHeld: json['isHeld'] as bool,
  action: _enum(PickAction.values, json['action'], PickAction.hold),
  isSteadyBuy: json['isSteadyBuy'] as bool? ?? false,
  suggestedEur: _number(json['suggestedEur']),
  sentiment: parseSentiment(json['sentiment']),
  confidence: _enum(PickConfidence.values, json['confidence'], PickConfidence.low),
  reason: json['reason'] as String,
  ruleNote: json['ruleNote'] as String,
  counterpoint: json['counterpoint'] as String,
  sources: [
    for (final s in json['sources'] as List<dynamic>? ?? const [])
      if (Uri.tryParse((s as Map<String, dynamic>)['url'] as String) case final url?
          when isWebLink(url))
        PickSource(title: s['title'] as String, source: s['source'] as String, url: url),
  ],
  goodNews: _parsePoints(json['goodNews']),
  badNews: _parsePoints(json['badNews']),
);
