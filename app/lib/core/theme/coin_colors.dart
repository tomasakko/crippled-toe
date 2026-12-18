import 'package:flutter/widgets.dart';

import 'tokens/tokens.dart';

/// A coin's brand colour, the same in its list row and its donut slice.
/// Coins without one get the chart series in fixed order.
Color coinColor(String symbol, {int fallbackIndex = 0}) {
  return switch (symbol.toUpperCase()) {
    'BTC' => Tokens.colorCoinBtc,
    'ETH' => Tokens.colorCoinEth,
    'SOL' => Tokens.colorCoinSol,
    'ADA' => Tokens.colorCoinAda,
    'XRP' => Tokens.colorCoinXrp,
    _ => _series[fallbackIndex.clamp(0, _series.length - 1)],
  };
}

const _series = [
  Tokens.colorChartSeries1,
  Tokens.colorChartSeries2,
  Tokens.colorChartSeries3,
  Tokens.colorChartSeries4,
  Tokens.colorChartSeries5,
  Tokens.colorChartSeries6,
  Tokens.colorChartOther,
];
