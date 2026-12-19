import 'package:material_ui/material_ui.dart';

import '../../../../core/format/money.dart';
import '../../../../core/theme/app_colors.dart';
import '../../../../core/theme/tokens/tokens.dart';
import '../../../../core/widgets/cut_corner_border.dart';
import '../../../../core/widgets/cyber_panel.dart';
import '../../domain/holding.dart';

/// One coin in "Your coins": tinted in the coin's colour, amount on the left,
/// euro value and change for the selected period on the right.
class CoinRow extends StatelessWidget {
  const CoinRow({super.key, required this.holding, required this.color, required this.period});

  final Holding holding;
  final Color color;
  final ChangePeriod period;

  @override
  Widget build(BuildContext context) {
    final colors = AppColors.of(context);
    final text = Theme.of(context).textTheme;
    final value = holding.valueEur;
    final pct = holding.changePercent(period);
    final amount = formatAmount(holding.amount, holding.symbol);
    final staked = holding.staked > 0 ? ' · ${formatAmount(holding.staked, '')}staked' : '';

    return _RowFrame(
      tint: color,
      badge: holding.symbol,
      title: holding.name,
      subtitle: '$amount$staked',
      value: value == null ? 'No € price' : formatEur(value),
      valueStyle: value == null ? text.bodySmall : null,
      trailing: Text(
        pct == null ? '—' : formatChange(pct),
        style: text.labelMedium?.copyWith(
          fontSize: Tokens.fontSizeMd,
          fontWeight: Tokens.fontWeightSemibold,
          color: pct == null
              ? colors.textMuted
              : pct >= 0
              ? colors.gain
              : colors.loss,
        ),
      ),
    );
  }
}

/// Euros on the exchange that aren't invested yet.
class CashRow extends StatelessWidget {
  const CashRow({super.key, required this.cashEur});

  final double cashEur;

  @override
  Widget build(BuildContext context) {
    final colors = AppColors.of(context);
    return _RowFrame(
      tint: null,
      badge: '€',
      badgeColor: colors.accent,
      title: 'Euro cash',
      subtitle: 'Ready to invest',
      value: formatEur(cashEur),
      trailing: const SizedBox.shrink(),
    );
  }
}

class _RowFrame extends StatelessWidget {
  const _RowFrame({
    required this.tint,
    required this.badge,
    required this.title,
    required this.subtitle,
    required this.value,
    required this.trailing,
    this.badgeColor,
    this.valueStyle,
  });

  final Color? tint;
  final String badge;
  final Color? badgeColor;
  final String title;
  final String subtitle;
  final String value;
  final TextStyle? valueStyle;
  final Widget trailing;

  @override
  Widget build(BuildContext context) {
    final colors = AppColors.of(context);
    final text = Theme.of(context).textTheme;
    return MergeSemantics(
      child: CyberPanel(
        tint: tint,
        cut: Tokens.cutMd,
        padding: const EdgeInsets.symmetric(horizontal: Tokens.space5, vertical: Tokens.space4),
        child: Row(
          children: [
            SizedBox.square(
              dimension: 40,
              child: DecoratedBox(
                decoration: ShapeDecoration(
                  color: colors.surfaceSolid,
                  shape: CutCornerBorder(
                    cut: Tokens.cutMd,
                    side: BorderSide(color: badgeColor ?? tint ?? colors.accent, width: 2),
                  ),
                ),
                child: Center(
                  child: FittedBox(
                    child: Padding(
                      padding: const EdgeInsets.all(Tokens.space2),
                      child: Text(
                        badge,
                        style: text.labelMedium?.copyWith(
                          fontSize: Tokens.fontSizeMd,
                          fontWeight: Tokens.fontWeightBold,
                          color: colors.text,
                          letterSpacing: Tokens.fontSizeMd * Tokens.fontLetterSpacingTight,
                        ),
                      ),
                    ),
                  ),
                ),
              ),
            ),
            const SizedBox(width: Tokens.space5),
            Expanded(
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Text(
                    title,
                    overflow: TextOverflow.ellipsis,
                    style: text.titleMedium?.copyWith(fontSize: Tokens.fontSizeMdPlus),
                  ),
                  const SizedBox(height: Tokens.space1),
                  Text(subtitle, overflow: TextOverflow.ellipsis, style: text.bodySmall),
                ],
              ),
            ),
            const SizedBox(width: Tokens.space4),
            Column(
              crossAxisAlignment: CrossAxisAlignment.end,
              children: [
                Text(value, style: valueStyle ?? text.titleMedium),
                const SizedBox(height: Tokens.space1),
                trailing,
              ],
            ),
          ],
        ),
      ),
    );
  }
}
