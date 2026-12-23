import 'package:flutter/foundation.dart';

/// Everything bought and sold for euros in one calendar year, fees included.
@immutable
class TradeYear {
  const TradeYear({
    required this.year,
    required this.spentEur,
    required this.receivedEur,
    required this.feesEur,
    required this.coins,
    required this.trades,
    this.warnings = const [],
  });

  final int year;
  final double spentEur;
  final double receivedEur;

  /// Only the fees the exchanges list.
  final double feesEur;
  final List<CoinTotals> coins;

  /// Newest first.
  final List<Trade> trades;

  /// Which trades are missing and why.
  final List<String> warnings;

  static const _yearsBack = 5;

  /// The years the backend offers, newest first.
  static List<int> available(DateTime now) => [
    for (var back = 0; back <= _yearsBack; back++) now.year - back,
  ];
}

/// What was traded in one coin over a year.
@immutable
class CoinTotals {
  const CoinTotals({
    required this.symbol,
    this.boughtAmount = 0,
    this.spentEur = 0,
    this.soldAmount = 0,
    this.receivedEur = 0,
    this.averageBuyPriceEur,
  });

  final String symbol;
  final double boughtAmount;
  final double spentEur;
  final double soldAmount;
  final double receivedEur;

  /// Null when nothing was bought.
  final double? averageBuyPriceEur;
}

@immutable
class Trade {
  const Trade({
    required this.isBuy,
    required this.symbol,
    required this.amount,
    required this.totalEur,
    required this.at,
    required this.exchange,
  });

  final bool isBuy;
  final String symbol;
  final double amount;

  /// What was paid or received, fee included.
  final double totalEur;
  final DateTime at;

  /// Name of the exchange, e.g. `Bitvavo`.
  final String exchange;
}
