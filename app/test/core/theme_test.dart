import 'package:crippled_toe/core/format/money.dart';
import 'package:crippled_toe/core/theme/app_colors.dart';
import 'package:crippled_toe/core/theme/app_theme.dart';
import 'package:crippled_toe/core/theme/coin_colors.dart';
import 'package:crippled_toe/core/theme/tokens/tokens.dart';
import 'package:crippled_toe/core/widgets/cut_corner_border.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';

void main() {
  group('AppTheme.cyber', () {
    final theme = AppTheme.cyber();

    test('carries the cyber AppColors extension', () {
      expect(theme.extension<AppColors>(), AppColors.cyber);
      expect(theme.colorScheme.primary, const Color(0xFF00E5FF));
    });

    test('Silkscreen for headings, Chakra Petch for body and numbers', () {
      expect(theme.textTheme.headlineSmall?.fontFamily, Tokens.fontFamilyDisplay);
      expect(theme.textTheme.bodyMedium?.fontFamily, Tokens.fontFamilyBody);
      expect(theme.textTheme.titleMedium?.fontFamily, Tokens.fontFamilyBody);
    });
  });

  test('AppColors lerp ends at the other theme', () {
    final other = AppColors.cyber.copyWith(accent: const Color(0xFFFF0000));
    expect(AppColors.cyber.lerp(other, 1).accent, const Color(0xFFFF0000));
    expect(AppColors.cyber.lerp(other, 0).accent, AppColors.cyber.accent);
  });

  test('coin colours: brand colours first, then chart series', () {
    expect(coinColor('btc'), Tokens.colorCoinBtc);
    expect(coinColor('KAS', fallbackIndex: 0), Tokens.colorChartSeries1);
    expect(coinColor('DOGE', fallbackIndex: 99), Tokens.colorChartOther);
  });

  test('CutCornerBorder clips top-right and bottom-left only', () {
    const border = CutCornerBorder(cut: 10);
    final path = border.getOuterPath(const Rect.fromLTWH(0, 0, 100, 50));
    expect(path.contains(const Offset(1, 1)), isTrue, reason: 'top-left kept');
    expect(path.contains(const Offset(99, 49)), isTrue, reason: 'bottom-right kept');
    expect(path.contains(const Offset(99, 1)), isFalse, reason: 'top-right cut');
    expect(path.contains(const Offset(1, 49)), isFalse, reason: 'bottom-left cut');
  });

  group('money format', () {
    test('euros', () {
      expect(formatEur(1234.5), '€1,234.50');
      expect(formatEur(0.52), '€0.52');
      expect(formatEur(-1000000), '−€1,000,000.00');
    });

    test('change always has an arrow and a sign', () {
      expect(formatChange(4.12), '▲ +4.1%');
      expect(formatChange(-2.4), '▼ −2.4%');
      expect(formatChange(0), '▲ +0.0%');
    });
  });
}
