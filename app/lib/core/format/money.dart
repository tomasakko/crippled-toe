import 'dart:math' as math;

final _thousands = RegExp(r'\B(?=(\d{3})+(?!\d))');

String _groupThousands(String digits) => digits.replaceAllMapped(_thousands, (_) => ',');

/// Euro amount with two decimals and thousands separators: `€1,234.50`.
String formatEur(double value) {
  final isNegative = value < 0;
  final [whole, cents] = value.abs().toStringAsFixed(2).split('.');
  return '${isNegative ? '−' : ''}€${_groupThousands(whole)}.$cents';
}

/// Signed percentage with an arrow, so gain/loss never relies on colour
/// alone: `▲ +4.1%`, `▼ −2.4%`.
String formatChange(double percent) {
  final digits = percent.abs().toStringAsFixed(1);
  return percent >= 0 ? '▲ +$digits%' : '▼ −$digits%';
}

/// Euro amount with an explicit sign, for profit & loss: `+€12.40`, `−€3.10`.
String formatSignedEur(double value) {
  final unsigned = formatEur(value.abs());
  return value < 0 ? '−$unsigned' : '+$unsigned';
}

/// Units of a coin, with as many decimals as matter (up to 8) and no
/// trailing zeros: `0.0221`, `2,400`.
String formatUnits(double amount) {
  final decimals = amount >= 1000
      ? 2
      : amount >= 1
      ? 4
      : 8;
  var fixed = amount.toStringAsFixed(decimals);
  if (fixed.contains('.')) fixed = fixed.replaceFirst(RegExp(r'\.?0+$'), '');
  final [whole, ...fraction] = fixed.split('.');
  return [_groupThousands(whole), ...fraction].join('.');
}

/// [formatUnits] with the ticker: `0.0221 BTC`, `2,400 KAS`.
String formatAmount(double amount, String symbol) => '${formatUnits(amount)} $symbol';

/// Whole-percent share for the allocation legend; `<1%` for tiny slices.
String formatShare(double share) {
  if (share > 0 && share < 0.005) return '<1%';
  return '${(share * 100).round()}%';
}

/// A coin price: [formatEur] from €1 up, more decimals below so small coins
/// stay readable: `€83,250.00`, `€0.4190`, `€0.0000123`.
String formatPriceEur(double value) {
  final size = value.abs();
  if (size >= 1) return formatEur(value);
  // Coins like SHIB cost far less than a cent: go on to the third digit that says something.
  final leadingZeros = size == 0 ? 0 : -(math.log(size) / math.ln10).floor() - 1;
  final decimals = (leadingZeros + _smallPriceDigits).clamp(_minSmallPriceDecimals, _maxDecimals);
  return '€${value.toStringAsFixed(decimals)}';
}

const _smallPriceDigits = 3;
const _minSmallPriceDecimals = 4;
const _maxDecimals = 12;

/// Whole euros for budgets and suggested amounts: `€100`, `€1,250`.
String formatWholeEur(double value) => '€${_groupThousands(value.round().toString())}';
