import 'package:crippled_toe/core/format/euro_input.dart';
import 'package:crippled_toe/core/format/money.dart';
import 'package:crippled_toe/core/format/time.dart';
import 'package:crippled_toe/core/theme/coin_colors.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:suite_ui/suite_ui.dart';

void main() {
  test('formatSignedEur', () {
    expect(formatSignedEur(12.4), '+€12.40');
    expect(formatSignedEur(-3.1), '−€3.10');
    expect(formatSignedEur(0), '+€0.00');
  });

  test('formatAmount trims zeros and groups thousands', () {
    expect(formatAmount(0.0221, 'BTC'), '0.0221 BTC');
    expect(formatAmount(2400, 'KAS'), '2,400 KAS');
    expect(formatAmount(3.4, 'SOL'), '3.4 SOL');
    expect(formatAmount(0.00000012, 'BTC'), '0.00000012 BTC');
    expect(formatAmount(1234.5678, 'ADA'), '1,234.57 ADA');
  });

  test('formatPriceEur keeps small coin prices readable', () {
    expect(formatPriceEur(83250), '€83,250.00');
    expect(formatPriceEur(0.419), '€0.4190');
    expect(formatPriceEur(0.00001234), '€0.0000123');
    expect(formatPriceEur(0.001), '€0.00100');
    expect(formatPriceEur(0), '€0.0000');
  });

  test('parseEur reads amounts the way the app and Dutch keyboards write them', () {
    expect(
      [
        '160',
        '160.5',
        '160,5',
        '0,420',
        '1,250',
        '83,250.50',
        '1.234,50',
        '1.234.567',
        ' 5. ',
      ].map(parseEur),
      [160, 160.5, 160.5, 0.42, 1250, 83250.5, 1234.5, 1234567, 5],
    );
    expect(['', '.', '1,2,3', '1.2.3', 'NaN', '-'].map(parseEur), everyElement(isNull));
  });

  test('formatShare', () {
    expect(formatShare(0.456), '46%');
    expect(formatShare(0.001), '<1%');
    expect(formatShare(0), '0%');
  });

  test('formatAgo', () {
    final now = DateTime.utc(2026, 12, 18, 12);
    expect(formatAgo(now.subtract(const Duration(seconds: 20)), now), 'just now');
    expect(formatAgo(now.subtract(const Duration(minutes: 2)), now), '2 min ago');
    expect(formatAgo(now.subtract(const Duration(hours: 3)), now), '3 h ago');
    expect(formatAgo(now.subtract(const Duration(days: 1)), now), '1 day ago');
  });

  test('coinColorsFor: brand colours, then series in order for the rest', () {
    expect(coinColorsFor(['KAS', 'BTC', 'DOGE']), [
      Tokens.colorChartSeries1,
      Tokens.colorCoinBtc,
      Tokens.colorChartSeries2,
    ]);
  });
}
