import 'package:material_ui/material_ui.dart';

import '../theme/app_colors.dart';
import '../theme/tokens/tokens.dart';
import 'cut_corner_border.dart';

/// A translucent panel with a hairline neon edge and clipped corners.
class CyberPanel extends StatelessWidget {
  const CyberPanel({
    super.key,
    required this.child,
    this.padding = const EdgeInsets.all(Tokens.space6),
    this.cut = Tokens.cutLg,
    this.tint,
  });

  final Widget child;
  final EdgeInsetsGeometry padding;
  final double cut;

  /// Optional brand colour, e.g. a coin's: fills at 16% with a 55% edge.
  final Color? tint;

  @override
  Widget build(BuildContext context) {
    final colors = AppColors.of(context);
    final tint = this.tint;
    return DecoratedBox(
      decoration: ShapeDecoration(
        color: tint?.withValues(alpha: Tokens.opacityCoinTintFill) ?? colors.surface,
        shape: CutCornerBorder(
          cut: cut,
          side: tint == null
              ? Tokens.borderHairline
              : BorderSide(color: tint.withValues(alpha: Tokens.opacityCoinTintEdge)),
        ),
      ),
      child: Padding(padding: padding, child: child),
    );
  }
}
