import 'package:flutter/foundation.dart';

enum RulesProfile { starter, riskTaker, custom }

enum BudgetPeriod { month, week, none }

enum BuyFrequency { week, month }

/// The user's own money rules (backend `MoneyRules`). Every suggested amount stays inside them.
@immutable
class MoneyRules {
  const MoneyRules({
    required this.profile,
    required this.budgetPeriod,
    required this.budgetEur,
    required this.bigCoinSharePercent,
    required this.maxPerCoinPercent,
    required this.minBuyEur,
    required this.isSteadyBuying,
    required this.steadyBuyingFrequency,
    required this.hasCoolDown,
    required this.coolDownJumpPercent,
    required this.maxPerPickPercent,
  });

  final RulesProfile profile;
  final BudgetPeriod budgetPeriod;
  final double budgetEur;

  /// Share of the budget for Bitcoin and Ethereum; the rest goes to small coins.
  final int bigCoinSharePercent;
  final int maxPerCoinPercent;
  final double minBuyEur;
  final bool isSteadyBuying;
  final BuyFrequency steadyBuyingFrequency;
  final bool hasCoolDown;
  final int coolDownJumpPercent;
  final int maxPerPickPercent;

  bool get hasBudget => budgetPeriod != BudgetPeriod.none;

  String get periodWord => budgetPeriod == BudgetPeriod.week ? 'week' : 'month';

  MoneyRules copyWith({
    RulesProfile? profile,
    BudgetPeriod? budgetPeriod,
    double? budgetEur,
    int? bigCoinSharePercent,
    int? maxPerCoinPercent,
    double? minBuyEur,
    bool? isSteadyBuying,
    BuyFrequency? steadyBuyingFrequency,
    bool? hasCoolDown,
    int? coolDownJumpPercent,
    int? maxPerPickPercent,
  }) => MoneyRules(
    profile: profile ?? this.profile,
    budgetPeriod: budgetPeriod ?? this.budgetPeriod,
    budgetEur: budgetEur ?? this.budgetEur,
    bigCoinSharePercent: bigCoinSharePercent ?? this.bigCoinSharePercent,
    maxPerCoinPercent: maxPerCoinPercent ?? this.maxPerCoinPercent,
    minBuyEur: minBuyEur ?? this.minBuyEur,
    isSteadyBuying: isSteadyBuying ?? this.isSteadyBuying,
    steadyBuyingFrequency: steadyBuyingFrequency ?? this.steadyBuyingFrequency,
    hasCoolDown: hasCoolDown ?? this.hasCoolDown,
    coolDownJumpPercent: coolDownJumpPercent ?? this.coolDownJumpPercent,
    maxPerPickPercent: maxPerPickPercent ?? this.maxPerPickPercent,
  );

  @override
  bool operator ==(Object other) =>
      other is MoneyRules &&
      other.profile == profile &&
      other.budgetPeriod == budgetPeriod &&
      other.budgetEur == budgetEur &&
      other.bigCoinSharePercent == bigCoinSharePercent &&
      other.maxPerCoinPercent == maxPerCoinPercent &&
      other.minBuyEur == minBuyEur &&
      other.isSteadyBuying == isSteadyBuying &&
      other.steadyBuyingFrequency == steadyBuyingFrequency &&
      other.hasCoolDown == hasCoolDown &&
      other.coolDownJumpPercent == coolDownJumpPercent &&
      other.maxPerPickPercent == maxPerPickPercent;

  @override
  int get hashCode => Object.hash(
    profile,
    budgetPeriod,
    budgetEur,
    bigCoinSharePercent,
    maxPerCoinPercent,
    minBuyEur,
    isSteadyBuying,
    steadyBuyingFrequency,
    hasCoolDown,
    coolDownJumpPercent,
    maxPerPickPercent,
  );
}

/// The saved rules (or Starter before setup) and both presets, from `GET /api/rules`.
@immutable
class RulesView {
  const RulesView({
    required this.rules,
    required this.isSet,
    required this.starter,
    required this.riskTaker,
  });

  final MoneyRules rules;
  final bool isSet;
  final MoneyRules starter;
  final MoneyRules riskTaker;

  MoneyRules preset(RulesProfile profile) =>
      profile == RulesProfile.riskTaker ? riskTaker : starter;
}
