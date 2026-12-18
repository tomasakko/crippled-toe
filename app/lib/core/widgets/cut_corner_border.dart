import 'dart:ui' show lerpDouble;

import 'package:material_ui/material_ui.dart';

/// The cyber panel shape: a rectangle with the top-right and bottom-left
/// corners clipped at 45°. [BeveledRectangleBorder] can't do this because it
/// cuts all four corners.
///
/// Use the `Tokens.cut*` sizes for [cut].
class CutCornerBorder extends OutlinedBorder {
  const CutCornerBorder({required this.cut, super.side});

  final double cut;

  Path _path(Rect rect, double inset) {
    final r = rect.deflate(inset);
    final c = (cut - inset).clamp(0.0, r.shortestSide / 2);
    return Path()
      ..moveTo(r.left, r.top)
      ..lineTo(r.right - c, r.top)
      ..lineTo(r.right, r.top + c)
      ..lineTo(r.right, r.bottom)
      ..lineTo(r.left + c, r.bottom)
      ..lineTo(r.left, r.bottom - c)
      ..close();
  }

  @override
  Path getOuterPath(Rect rect, {TextDirection? textDirection}) => _path(rect, 0);

  @override
  Path getInnerPath(Rect rect, {TextDirection? textDirection}) => _path(rect, side.strokeInset);

  @override
  EdgeInsetsGeometry get dimensions => EdgeInsets.all(side.strokeInset);

  @override
  void paint(Canvas canvas, Rect rect, {TextDirection? textDirection}) {
    if (side.style == BorderStyle.none || side.width == 0) return;
    canvas.drawPath(_path(rect, side.width / 2), side.toPaint());
  }

  @override
  CutCornerBorder copyWith({BorderSide? side, double? cut}) =>
      CutCornerBorder(cut: cut ?? this.cut, side: side ?? this.side);

  @override
  ShapeBorder scale(double t) => CutCornerBorder(cut: cut * t, side: side.scale(t));

  @override
  ShapeBorder? lerpFrom(ShapeBorder? a, double t) {
    if (a is CutCornerBorder) {
      return CutCornerBorder(
        cut: lerpDouble(a.cut, cut, t)!,
        side: BorderSide.lerp(a.side, side, t),
      );
    }
    return super.lerpFrom(a, t);
  }

  @override
  ShapeBorder? lerpTo(ShapeBorder? b, double t) {
    if (b is CutCornerBorder) {
      return CutCornerBorder(
        cut: lerpDouble(cut, b.cut, t)!,
        side: BorderSide.lerp(side, b.side, t),
      );
    }
    return super.lerpTo(b, t);
  }

  @override
  bool operator ==(Object other) =>
      other is CutCornerBorder && other.cut == cut && other.side == side;

  @override
  int get hashCode => Object.hash(cut, side);
}
