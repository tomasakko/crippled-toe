import 'package:flutter/foundation.dart';

/// A live euro price for one coin, pushed by the backend.
@immutable
class PriceTick {
  const PriceTick({
    required this.symbol,
    required this.priceEur,
    required this.at,
    this.change1dPercent,
  });

  /// Ticker, e.g. `BTC`.
  final String symbol;
  final double priceEur;

  /// Change against 24 hours ago, in percent; null when unknown.
  final double? change1dPercent;
  final DateTime at;
}

/// Streams live prices for the coins on screen.
abstract interface class LivePriceSource {
  /// Prices for [symbols] as they change, starting with the latest known ones.
  /// Errors with [LivePricesUnavailableException] while the line is down; it is
  /// retried inside, and prices follow on the same stream once it is back.
  Stream<PriceTick> watch(Set<String> symbols);
}

class LivePricesUnavailableException implements Exception {
  const LivePricesUnavailableException(this.message);

  final String message;

  @override
  String toString() => message;
}
