import 'dart:async';

import 'package:crippled_toe/features/portfolio/domain/live_prices.dart';

/// Live prices a test pushes by hand with [send]; silent until then.
class FakeLivePriceSource implements LivePriceSource {
  final _ticks = StreamController<PriceTick>.broadcast();

  /// The tickers of the latest [watch] call.
  Set<String>? watched;

  @override
  Stream<PriceTick> watch(Set<String> symbols) {
    watched = symbols;
    return _ticks.stream;
  }

  void drop() => _ticks.addError(const LivePricesUnavailableException('The line dropped.'));

  void send(String symbol, double priceEur, {double? change1dPercent}) => _ticks.add(
    PriceTick(
      symbol: symbol,
      priceEur: priceEur,
      change1dPercent: change1dPercent,
      at: DateTime.utc(2026, 12, 19),
    ),
  );
}
