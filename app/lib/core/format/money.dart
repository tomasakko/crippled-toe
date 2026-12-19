/// Euro amount with two decimals and thousands separators: `€1,234.50`.
String formatEur(double value) {
  final negative = value < 0;
  final fixed = value.abs().toStringAsFixed(2);
  final parts = fixed.split('.');
  final whole = parts[0].replaceAllMapped(RegExp(r'\B(?=(\d{3})+(?!\d))'), (_) => ',');
  return '${negative ? '−' : ''}€$whole.${parts[1]}';
}

/// Signed percentage with an arrow, so gain/loss never relies on colour
/// alone: `▲ +4.1%`, `▼ −2.4%`.
String formatChange(double percent) {
  final up = percent >= 0;
  final digits = percent.abs().toStringAsFixed(1);
  return up ? '▲ +$digits%' : '▼ −$digits%';
}

/// Euro amount with an explicit sign, for profit & loss: `+€12.40`, `−€3.10`.
String formatSignedEur(double value) {
  final plain = formatEur(value.abs());
  return value < 0 ? '−$plain' : '+$plain';
}

/// Units of a coin, with as many decimals as matter (up to 8) and no
/// trailing zeros: `0.0221 BTC`, `2,400 KAS`.
String formatAmount(double amount, String symbol) {
  final decimals = amount >= 1000
      ? 2
      : amount >= 1
      ? 4
      : 8;
  var fixed = amount.toStringAsFixed(decimals);
  if (fixed.contains('.')) fixed = fixed.replaceFirst(RegExp(r'\.?0+$'), '');
  final parts = fixed.split('.');
  final whole = parts[0].replaceAllMapped(RegExp(r'\B(?=(\d{3})+(?!\d))'), (_) => ',');
  return '${parts.length > 1 ? '$whole.${parts[1]}' : whole} $symbol';
}

/// Whole-percent share for the allocation legend; `<1%` for tiny slices.
String formatShare(double share) {
  if (share > 0 && share < 0.005) return '<1%';
  return '${(share * 100).round()}%';
}
