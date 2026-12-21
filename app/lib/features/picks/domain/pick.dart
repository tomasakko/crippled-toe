import 'package:flutter/foundation.dart';

import '../../news/domain/coin_news.dart';
import 'money_rules.dart';

enum PickAction { buy, hold }

enum PickConfidence { low, medium, high }

@immutable
class PickSource {
  const PickSource({required this.title, required this.source, required this.url});

  final String title;
  final String source;
  final Uri url;
}

/// One suggestion: buy or hold a coin, a euro amount inside the rules, and why.
@immutable
class Pick {
  const Pick({
    required this.symbol,
    required this.name,
    required this.isHeld,
    required this.action,
    required this.isSteadyBuy,
    required this.suggestedEur,
    required this.sentiment,
    required this.confidence,
    required this.reason,
    required this.ruleNote,
    required this.counterpoint,
    required this.sources,
    this.goodNews = const [],
    this.badNews = const [],
  });

  final String symbol;
  final String name;

  /// False for a "Start with" idea: a coin the user doesn't own yet.
  final bool isHeld;
  final PickAction action;

  /// The amount comes from the steady buying rule, not from the news.
  final bool isSteadyBuy;
  final double suggestedEur;
  final Sentiment? sentiment;
  final PickConfidence confidence;

  /// The news take in short (LLM text: shown, never trusted).
  final String reason;

  /// Which money rule set or limited the amount.
  final String ruleNote;
  final String counterpoint;
  final List<PickSource> sources;

  /// Good and bad points in the news (LLM text), so the user can weigh both.
  final List<NewsPoint> goodNews;
  final List<NewsPoint> badNews;

  String get actionLabel => switch (this) {
    Pick(action: PickAction.hold, isHeld: false) => 'Not now',
    Pick(action: PickAction.hold) => 'Hold, don’t add',
    Pick(isSteadyBuy: true) => 'Steady buy',
    Pick(isHeld: true) => 'Add more',
    _ => 'New idea',
  };
}

@immutable
class PicksResult {
  const PicksResult({
    required this.madeAt,
    required this.rules,
    required this.isRulesSet,
    required this.suggestedTotalEur,
    this.spentThisPeriodEur = 0,
    this.budgetLeftEur,
    this.cashEur = 0,
    required this.picks,
    required this.warnings,
  });

  final DateTime madeAt;
  final MoneyRules rules;

  /// False until the user saved rules; the picks then follow Starter.
  final bool isRulesSet;
  final double suggestedTotalEur;

  /// Euros spent on buys since this budget period started.
  final double spentThisPeriodEur;

  /// Budget minus what was spent; null without a fixed budget.
  final double? budgetLeftEur;

  /// Euros on the exchange, ready to buy with.
  final double cashEur;
  final List<Pick> picks;
  final List<String> warnings;

  List<Pick> get forYourCoins => [
    for (final p in picks)
      if (p.isHeld) p,
  ];
  List<Pick> get startWith => [
    for (final p in picks)
      if (!p.isHeld) p,
  ];

  Pick? forCoin(String symbol) {
    for (final p in picks) {
      if (p.symbol == symbol) return p;
    }
    return null;
  }
}

/// How the logged picks did: [right] of [judged] went the way they said after a week.
@immutable
class PickTrackRecord {
  const PickTrackRecord({required this.judged, required this.right, required this.logged});

  final int judged;
  final int right;
  final int logged;
}

abstract interface class PicksRepository {
  Future<RulesView> fetchRules();

  /// Throws [RulesRequestException] when the backend refuses the rules.
  Future<RulesView> saveRules(MoneyRules rules);

  Future<PicksResult> fetchPicks();

  Future<PickTrackRecord> fetchTrackRecord();
}

class RulesRequestException implements Exception {
  const RulesRequestException(this.message);

  final String message;

  @override
  String toString() => message;
}
