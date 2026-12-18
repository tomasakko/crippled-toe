import 'package:flutter/foundation.dart';

/// One coin the user holds, valued in euros.
@immutable
class Holding {
  const Holding({
    required this.symbol,
    required this.name,
    required this.amount,
    required this.priceEur,
    required this.change24hPercent,
  });

  /// Ticker, e.g. `BTC`.
  final String symbol;
  final String name;

  /// Units held.
  final double amount;
  final double priceEur;

  /// Price change over the last 24 hours, in percent (−3.2 means −3.2%).
  final double change24hPercent;

  double get valueEur => amount * priceEur;

  @override
  bool operator ==(Object other) =>
      other is Holding &&
      other.symbol == symbol &&
      other.name == name &&
      other.amount == amount &&
      other.priceEur == priceEur &&
      other.change24hPercent == change24hPercent;

  @override
  int get hashCode => Object.hash(symbol, name, amount, priceEur, change24hPercent);
}

/// All holdings plus derived totals.
@immutable
class Portfolio {
  const Portfolio(this.holdings);

  final List<Holding> holdings;

  double get totalEur => holdings.fold(0, (sum, h) => sum + h.valueEur);

  /// Share of the total per holding, 0..1. Empty portfolio: all zero.
  double shareOf(Holding holding) => totalEur == 0 ? 0 : holding.valueEur / totalEur;
}
