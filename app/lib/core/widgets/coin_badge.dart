import 'package:material_ui/material_ui.dart';
import 'package:suite_ui/suite_ui.dart';

/// A coin's ticker in a dark square ringed with the coin's colour.
class CoinBadge extends StatelessWidget {
  const CoinBadge({super.key, required this.label, required this.color});

  final String label;
  final Color color;

  @override
  Widget build(BuildContext context) {
    final colors = SuiteColors.of(context);
    return SizedBox.square(
      dimension: Tokens.sizeAvatar,
      child: DecoratedBox(
        decoration: ShapeDecoration(
          color: colors.surfaceSolid,
          shape: CutCornerBorder(
            cut: Tokens.cutMd,
            side: BorderSide(color: color, width: Tokens.sizeStrokeThick),
          ),
        ),
        child: Center(
          child: FittedBox(
            child: Padding(
              padding: const EdgeInsets.all(Tokens.space2),
              child: Text(
                label,
                style: Theme.of(context).textTheme.labelMedium?.copyWith(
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
    );
  }
}
