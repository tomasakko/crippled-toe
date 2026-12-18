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
