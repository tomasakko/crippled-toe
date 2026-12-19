import 'package:material_ui/material_ui.dart';

import '../../../../core/theme/app_colors.dart';
import '../../../../core/theme/tokens/tokens.dart';
import '../../../../core/widgets/cut_corner_border.dart';
import '../../domain/holding.dart';

/// Segmented 1D / 1W / 1Y switch with clipped corners.
class PeriodToggle extends StatelessWidget {
  const PeriodToggle({super.key, required this.selected, required this.onChanged});

  final ChangePeriod selected;
  final ValueChanged<ChangePeriod> onChanged;

  @override
  Widget build(BuildContext context) {
    final colors = AppColors.of(context);
    return Semantics(
      label: 'Period',
      container: true,
      child: DecoratedBox(
        decoration: ShapeDecoration(
          color: colors.surface,
          shape: const CutCornerBorder(cut: Tokens.cutMd, side: Tokens.borderHairline),
        ),
        child: Padding(
          padding: const EdgeInsets.all(Tokens.space2),
          child: Row(
            children: [
              for (final (i, period) in ChangePeriod.values.indexed) ...[
                if (i > 0) const SizedBox(width: Tokens.space2),
                Expanded(
                  child: _Segment(
                    period: period,
                    selected: period == selected,
                    onTap: () => onChanged(period),
                  ),
                ),
              ],
            ],
          ),
        ),
      ),
    );
  }
}

class _Segment extends StatelessWidget {
  const _Segment({required this.period, required this.selected, required this.onTap});

  final ChangePeriod period;
  final bool selected;
  final VoidCallback onTap;

  @override
  Widget build(BuildContext context) {
    final colors = AppColors.of(context);
    return Semantics(
      button: true,
      selected: selected,
      child: Material(
        color: selected ? colors.accent : Colors.transparent,
        shape: const CutCornerBorder(cut: Tokens.cutSm),
        clipBehavior: Clip.antiAlias,
        child: InkWell(
          key: Key('period-${period.label}'),
          onTap: onTap,
          child: SizedBox(
            height: Tokens.sizeSearchHeight,
            child: Center(
              child: Text(
                period.label,
                style: TextStyle(
                  fontFamily: Tokens.fontFamilyBody,
                  fontSize: Tokens.fontSizeMdPlus,
                  fontWeight: Tokens.fontWeightBold,
                  letterSpacing: Tokens.fontSizeMdPlus * Tokens.fontLetterSpacingWide,
                  color: selected ? colors.onAccent : colors.textMuted,
                ),
              ),
            ),
          ),
        ),
      ),
    );
  }
}
