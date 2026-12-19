import 'package:material_ui/material_ui.dart';
import 'package:suite_ui/suite_ui.dart';

import '../../../../core/format/money.dart';
import '../../domain/holding.dart';

/// "PROFIT & LOSS · TODAY" with the big signed euro amount and percentage.
/// [change] is null when no coin has price history for the period.
class PnlHeadline extends StatelessWidget {
  const PnlHeadline({super.key, required this.period, required this.change});

  final ChangePeriod period;
  final PeriodChange? change;

  @override
  Widget build(BuildContext context) {
    final colors = SuiteColors.of(context);
    final text = Theme.of(context).textTheme;
    final change = this.change;
    final color = change == null
        ? colors.textMuted
        : change.isGain
        ? colors.gain
        : colors.loss;

    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        Text(
          'PROFIT & LOSS · ${period.headlineLabel.toUpperCase()}',
          style: text.labelMedium?.copyWith(
            color: colors.textMuted,
            fontWeight: Tokens.fontWeightSemibold,
            letterSpacing: Tokens.fontSizeSm * Tokens.fontLetterSpacingWider,
          ),
        ),
        const SizedBox(height: Tokens.space3),
        Wrap(
          crossAxisAlignment: WrapCrossAlignment.end,
          spacing: Tokens.space25,
          runSpacing: Tokens.space2,
          children: [
            Text(
              change == null ? '—' : formatSignedEur(change.eur),
              key: const Key('pnl-amount'),
              style: TextStyle(
                fontFamily: Tokens.fontFamilyBody,
                fontSize: Tokens.fontSizeJumbo,
                height: Tokens.fontLineHeightNone,
                fontWeight: Tokens.fontWeightBold,
                color: color,
                fontFeatures: const [FontFeature.tabularFigures()],
                shadows: [
                  Shadow(
                    color: color.withValues(alpha: Tokens.opacityGlow),
                    blurRadius: Tokens.blurGlow,
                  ),
                ],
              ),
            ),
            Padding(
              padding: const EdgeInsets.only(bottom: Tokens.space1),
              child: Text(
                change == null ? 'No price history yet' : formatChange(change.percent),
                style: text.titleMedium?.copyWith(color: color),
              ),
            ),
          ],
        ),
      ],
    );
  }
}
