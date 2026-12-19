import 'package:flutter/widgets.dart';
import 'package:suite_ui/suite_ui.dart';

const _brandColors = {
  'BTC': Tokens.colorCoinBtc,
  'ETH': Tokens.colorCoinEth,
  'SOL': Tokens.colorCoinSol,
  'ADA': Tokens.colorCoinAda,
  'XRP': Tokens.colorCoinXrp,
};

/// Chart series in fixed order, for coins without a brand colour; "Other" last.
const _series = [
  Tokens.colorChartSeries1,
  Tokens.colorChartSeries2,
  Tokens.colorChartSeries3,
  Tokens.colorChartSeries4,
  Tokens.colorChartSeries5,
  Tokens.colorChartSeries6,
  Tokens.colorChartOther,
];

bool hasBrandColor(String symbol) => _brandColors.containsKey(symbol.toUpperCase());

/// A coin's brand colour, the same in its list row and its donut slice.
/// Coins without one get the chart series in fixed order.
Color coinColor(String symbol, {int fallbackIndex = 0}) =>
    _brandColors[symbol.toUpperCase()] ?? _series[fallbackIndex.clamp(0, _series.length - 1)];

/// Colours for a list of coins in display order: brand colours where a coin
/// has one, then the chart series in fixed order for the rest.
List<Color> coinColorsFor(Iterable<String> symbols) {
  var nextFallback = 0;
  return [
    for (final symbol in symbols)
      hasBrandColor(symbol) ? coinColor(symbol) : coinColor(symbol, fallbackIndex: nextFallback++),
  ];
}
