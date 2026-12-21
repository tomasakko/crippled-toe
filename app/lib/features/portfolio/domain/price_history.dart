import 'package:flutter/foundation.dart';

import 'holding.dart';

/// How far back a price chart reaches.
enum HistoryRange {
  day('1D'),
  week('1W'),
  month('1M'),
  year('1Y');

  const HistoryRange(this.label);

  /// Toggle label and API value, e.g. `1W`.
  final String label;
}

extension ChangePeriodRange on ChangePeriod {
  /// The chart that shows this period's change.
  HistoryRange get historyRange => switch (this) {
    ChangePeriod.day => HistoryRange.day,
    ChangePeriod.week => HistoryRange.week,
    ChangePeriod.year => HistoryRange.year,
  };
}

/// A coin's euro price at one moment.
@immutable
class PricePoint {
  const PricePoint(this.time, this.priceEur);

  final DateTime time;
  final double priceEur;

  @override
  bool operator ==(Object other) =>
      other is PricePoint && other.time == time && other.priceEur == priceEur;

  @override
  int get hashCode => Object.hash(time, priceEur);
}

/// Price charts per ticker, oldest point first. Coins without a chart are missing.
typedef PriceHistory = Map<String, List<PricePoint>>;

/// [points] ending at [livePriceEur] when given, so a chart ends where the
/// coin row's price is now.
List<PricePoint> endingAtLivePrice(List<PricePoint> points, double? livePriceEur, DateTime now) {
  if (livePriceEur == null || points.isEmpty || !now.isAfter(points.last.time)) return points;
  return [...points, PricePoint(now, livePriceEur)];
}

/// Lowest and highest price in [points], which must not be empty.
({double low, double high}) priceBounds(List<PricePoint> points) {
  var low = points.first.priceEur;
  var high = low;
  for (final point in points) {
    if (point.priceEur < low) low = point.priceEur;
    if (point.priceEur > high) high = point.priceEur;
  }
  return (low: low, high: high);
}
