import 'package:material_ui/material_ui.dart';
import 'package:suite_ui/suite_ui.dart';

import '../../../../core/format/money.dart';
import '../../domain/price_history.dart';

/// A small price line for a coin row. Decoration only: the row already says
/// how the price moved, so screen readers skip it.
class PriceSparkline extends StatelessWidget {
  const PriceSparkline({
    super.key,
    required this.points,
    required this.color,
    this.width = Tokens.sizeSparklineWidth,
  });

  final List<PricePoint> points;
  final Color color;
  final double width;

  @override
  Widget build(BuildContext context) => ExcludeSemantics(
    child: SizedBox(
      width: width,
      height: Tokens.sizeSparklineHeight,
      child: points.length < 2
          ? null
          : CustomPaint(
              painter: _PriceLinePainter(points: points, color: color),
            ),
    ),
  );
}

/// A coin's price over a range: line and soft fill in the coin's colour on a
/// light grid. Hover or drag to read the price at a moment; otherwise the
/// latest price shows above the chart.
class PriceChart extends StatefulWidget {
  const PriceChart({
    super.key,
    required this.points,
    required this.color,
    required this.range,
    this.semanticName = 'Price chart',
  });

  /// Oldest first, at least two.
  final List<PricePoint> points;
  final Color color;
  final HistoryRange range;

  /// What screen readers call the chart.
  final String semanticName;

  @override
  State<PriceChart> createState() => _PriceChartState();
}

class _PriceChartState extends State<PriceChart> {
  int? _selected;

  void _select(Offset position, double width) {
    final index = nearestPoint(widget.points, position.dx / width);
    if (index != _selected) setState(() => _selected = index);
  }

  void _clear() {
    if (mounted && _selected != null) setState(() => _selected = null);
  }

  @override
  void didUpdateWidget(PriceChart old) {
    super.didUpdateWidget(old);
    if (old.range != widget.range || old.points.length != widget.points.length) _selected = null;
  }

  @override
  Widget build(BuildContext context) {
    final colors = SuiteColors.of(context);
    final text = Theme.of(context).textTheme;
    final points = widget.points;
    final shown = points[_selected ?? points.length - 1];
    final bounds = priceBounds(points);

    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        Row(
          crossAxisAlignment: CrossAxisAlignment.baseline,
          textBaseline: TextBaseline.alphabetic,
          children: [
            Text(
              formatPriceEur(shown.priceEur),
              key: const Key('chart-price'),
              style: text.titleLarge?.copyWith(fontFamily: Tokens.fontFamilyBody),
            ),
            const SizedBox(width: Tokens.space4),
            Expanded(
              child: Text(
                _selected == null ? 'now' : formatChartTime(shown.time, widget.range),
                key: const Key('chart-time'),
                style: text.bodySmall,
              ),
            ),
          ],
        ),
        const SizedBox(height: Tokens.space5),
        Semantics(
          label:
              '${widget.semanticName}, ${formatPriceEur(points.first.priceEur)} to '
              '${formatPriceEur(points.last.priceEur)}, '
              'high ${formatPriceEur(bounds.high)}, low ${formatPriceEur(bounds.low)}',
          child: SizedBox(
            height: Tokens.sizeChartHeight,
            child: LayoutBuilder(
              builder: (context, constraints) => MouseRegion(
                onHover: (event) => _select(event.localPosition, constraints.maxWidth),
                onExit: (_) => _clear(),
                child: GestureDetector(
                  onHorizontalDragStart: (d) => _select(d.localPosition, constraints.maxWidth),
                  onHorizontalDragUpdate: (d) => _select(d.localPosition, constraints.maxWidth),
                  onHorizontalDragEnd: (_) => _clear(),
                  onHorizontalDragCancel: _clear,
                  onTapDown: (d) => _select(d.localPosition, constraints.maxWidth),
                  onTapUp: (_) => _clear(),
                  onTapCancel: _clear,
                  child: CustomPaint(
                    size: Size.infinite,
                    painter: _PriceLinePainter(
                      points: points,
                      color: widget.color,
                      gridColor: Tokens.colorChartGrid,
                      fillOpacity: Tokens.opacityCoinTintFill,
                      selected: _selected,
                      dotEdge: colors.surfaceSolid,
                    ),
                  ),
                ),
              ),
            ),
          ),
        ),
      ],
    );
  }
}

/// Draws [points] edge to edge, scaled between their own low and high.
class _PriceLinePainter extends CustomPainter {
  _PriceLinePainter({
    required this.points,
    required this.color,
    this.gridColor,
    this.fillOpacity,
    this.selected,
    this.dotEdge,
  });

  final List<PricePoint> points;
  final Color color;

  /// Three level lines behind the price; none when null.
  final Color? gridColor;

  /// Opacity at the top of the fill under the line; no fill when null.
  final double? fillOpacity;

  /// Index of the point to mark with a dot and a guide line.
  final int? selected;
  final Color? dotEdge;

  static const _gridLines = 3;

  @override
  void paint(Canvas canvas, Size size) {
    if (points.length < 2) return;
    final (:low, :high) = priceBounds(points);
    // Keep the line off the edges so its stroke and dot aren't clipped.
    const inset = Tokens.sizeStrokeThick;
    final span = high - low;
    Offset at(int i) => Offset(
      inset + timeShare(points, i) * (size.width - 2 * inset),
      span == 0
          ? size.height / 2
          : inset + (high - points[i].priceEur) / span * (size.height - 2 * inset),
    );

    final grid = gridColor;
    if (grid != null) {
      final paint = Paint()
        ..color = grid
        ..strokeWidth = Tokens.borderHairline.width;
      for (var i = 0; i < _gridLines; i++) {
        final y = inset + i / (_gridLines - 1) * (size.height - 2 * inset);
        canvas.drawLine(Offset(0, y), Offset(size.width, y), paint);
      }
    }

    final line = Path()..moveTo(at(0).dx, at(0).dy);
    for (var i = 1; i < points.length; i++) {
      line.lineTo(at(i).dx, at(i).dy);
    }

    final fill = fillOpacity;
    if (fill != null) {
      final area = Path.from(line)
        ..lineTo(size.width, size.height)
        ..lineTo(0, size.height)
        ..close();
      canvas.drawPath(
        area,
        Paint()
          ..shader = LinearGradient(
            begin: Alignment.topCenter,
            end: Alignment.bottomCenter,
            colors: [
              color.withValues(alpha: fill),
              color.withValues(alpha: 0),
            ],
          ).createShader(Offset.zero & size),
      );
    }

    canvas.drawPath(
      line,
      Paint()
        ..color = color
        ..style = PaintingStyle.stroke
        ..strokeWidth = Tokens.sizeStrokeThick
        ..strokeJoin = StrokeJoin.round
        ..strokeCap = StrokeCap.round,
    );

    final index = selected;
    if (index != null) {
      final point = at(index);
      canvas.drawLine(
        Offset(point.dx, 0),
        Offset(point.dx, size.height),
        Paint()
          ..color = color.withValues(alpha: Tokens.opacityCoinTintEdge)
          ..strokeWidth = Tokens.borderHairline.width,
      );
      canvas.drawCircle(point, Tokens.sizeChartDot / 2, Paint()..color = color);
      if (dotEdge case final edge?) {
        canvas.drawCircle(
          point,
          Tokens.sizeChartDot / 2,
          Paint()
            ..color = edge
            ..style = PaintingStyle.stroke
            ..strokeWidth = Tokens.sizeStrokeThick,
        );
      }
    }
  }

  @override
  bool shouldRepaint(_PriceLinePainter old) =>
      old.points != points ||
      old.color != color ||
      old.selected != selected ||
      old.gridColor != gridColor ||
      old.fillOpacity != fillOpacity ||
      old.dotEdge != dotEdge;
}

const _months = [
  'Jan',
  'Feb',
  'Mar',
  'Apr',
  'May',
  'Jun',
  'Jul',
  'Aug',
  'Sep',
  'Oct',
  'Nov',
  'Dec',
];

/// A moment on a price chart, in local time, as precise as the chart's
/// range: `14:30` for a day, `18 Dec 14:00` for a week or month, `18 Dec 2026` for a year.
String formatChartTime(DateTime time, HistoryRange range) {
  final local = time.toLocal();
  String two(int n) => n.toString().padLeft(2, '0');
  final clock = '${two(local.hour)}:${two(local.minute)}';
  final date = '${local.day} ${_months[local.month - 1]}';
  return switch (range) {
    HistoryRange.day => clock,
    HistoryRange.week || HistoryRange.month => '$date $clock',
    HistoryRange.year => '$date ${local.year}',
  };
}
