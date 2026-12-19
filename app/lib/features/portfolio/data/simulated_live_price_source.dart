import 'dart:async';
import 'dart:math' as math;

import '../domain/live_prices.dart';

/// Fake live prices for demo mode, tests and Widgetbook: every [interval]
/// each coin takes a small random step (at most [maxStepPercent]) from its
/// start price.
class SimulatedLivePriceSource implements LivePriceSource {
  SimulatedLivePriceSource({
    required this.startPrices,
    this.interval = const Duration(seconds: 1),
    math.Random? random,
  }) : _random = random ?? math.Random();

  /// Euro price per ticker to start from; other coins aren't simulated.
  final Map<String, double> startPrices;
  final Duration interval;
  final math.Random _random;

  static const maxStepPercent = 0.3;

  @override
  Stream<PriceTick> watch(Set<String> symbols) {
    final prices = {for (final symbol in symbols) symbol: ?startPrices[symbol]};
    return Stream.periodic(interval).expand((_) {
      final now = DateTime.now();
      return [
        for (final MapEntry(key: symbol, value: price) in prices.entries)
          PriceTick(symbol: symbol, priceEur: prices[symbol] = _step(price), at: now),
      ];
    });
  }

  double _step(double price) => price * (1 + (_random.nextDouble() * 2 - 1) * maxStepPercent / 100);
}
