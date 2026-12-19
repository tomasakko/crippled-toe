import 'dart:math' as math;

import 'package:material_ui/material_ui.dart';

import '../../../../core/format/money.dart';
import '../../../../core/theme/app_colors.dart';
import '../../../../core/theme/tokens/tokens.dart';
import '../../../../core/widgets/cyber_panel.dart';

/// One slice of the allocation donut.
@immutable
class AllocationSlice {
  const AllocationSlice({required this.label, required this.share, required this.color});

  /// Ticker shown in the legend, e.g. `BTC`, `EUR` or `Other`.
  final String label;

  /// 0..1.
  final double share;
  final Color color;
}

/// Donut of what the portfolio is made of, with the total in the middle and
/// a legend beside it. Slices keep small gaps so close colours (ETH and SOL)
/// stay apart.
class AllocationPanel extends StatelessWidget {
  const AllocationPanel({super.key, required this.slices, required this.totalEur});

  final List<AllocationSlice> slices;
  final double totalEur;

  static const double size = 132;

  @override
  Widget build(BuildContext context) {
    final colors = AppColors.of(context);
    final text = Theme.of(context).textTheme;
    final description = slices.map((s) => '${s.label} ${formatShare(s.share)}').join(', ');

    return CyberPanel(
      padding: const EdgeInsets.all(Tokens.space6),
      child: Row(
        children: [
          Semantics(
            label: 'Allocation: $description. Total ${formatEur(totalEur)}',
            excludeSemantics: true,
            child: SizedBox.square(
              dimension: size,
              child: CustomPaint(
                painter: _DonutPainter(slices: slices, track: colors.surfaceSolid),
                child: Center(
                  child: Column(
                    mainAxisSize: MainAxisSize.min,
                    children: [
                      Text('TOTAL', style: text.labelSmall?.copyWith(fontSize: Tokens.fontSize2xs)),
                      FittedBox(
                        child: Padding(
                          padding: const EdgeInsets.symmetric(horizontal: Tokens.space55),
                          child: Text(
                            formatEur(totalEur),
                            key: const Key('portfolio-total'),
                            style: text.titleMedium?.copyWith(
                              fontSize: Tokens.fontSizeXl,
                              fontWeight: Tokens.fontWeightBold,
                            ),
                          ),
                        ),
                      ),
                    ],
                  ),
                ),
              ),
            ),
          ),
          const SizedBox(width: Tokens.space55),
          Expanded(
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.stretch,
              children: [
                for (final s in slices)
                  Padding(
                    padding: const EdgeInsets.symmetric(vertical: 3.5),
                    child: Row(
                      children: [
                        SizedBox.square(dimension: 10, child: ColoredBox(color: s.color)),
                        const SizedBox(width: Tokens.space4),
                        Expanded(
                          child: Text(
                            s.label,
                            overflow: TextOverflow.ellipsis,
                            style: text.labelMedium?.copyWith(
                              fontSize: Tokens.fontSizeMd,
                              fontWeight: Tokens.fontWeightSemibold,
                              color: colors.textSecondary,
                              letterSpacing: Tokens.fontSizeMd * Tokens.fontLetterSpacingNormal,
                            ),
                          ),
                        ),
                        Text(
                          formatShare(s.share),
                          style: text.labelMedium?.copyWith(
                            fontSize: Tokens.fontSizeMd,
                            fontWeight: Tokens.fontWeightSemibold,
                            color: colors.text,
                          ),
                        ),
                      ],
                    ),
                  ),
              ],
            ),
          ),
        ],
      ),
    );
  }
}

class _DonutPainter extends CustomPainter {
  _DonutPainter({required this.slices, required this.track});

  final List<AllocationSlice> slices;
  final Color track;

  static const stroke = 12.0;
  static const gapPx = 2.0;

  @override
  void paint(Canvas canvas, Size size) {
    final radius = size.shortestSide / 2 - stroke / 2 - 0.5;
    final rect = Rect.fromCircle(center: size.center(Offset.zero), radius: radius);
    final paint = Paint()
      ..style = PaintingStyle.stroke
      ..strokeWidth = stroke;
    canvas.drawCircle(rect.center, radius, paint..color = track);

    final visible = slices.where((s) => s.share > 0).toList();
    final gap = visible.length > 1 ? gapPx / radius : 0.0;
    var start = -math.pi / 2;
    for (final s in visible) {
      final sweep = s.share * 2 * math.pi;
      final drawn = math.max(sweep - gap, 0.0);
      if (drawn > 0) canvas.drawArc(rect, start, drawn, false, paint..color = s.color);
      start += sweep;
    }
  }

  @override
  bool shouldRepaint(_DonutPainter old) => old.slices != slices || old.track != track;
}
