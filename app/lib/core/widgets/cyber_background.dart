import 'dart:math' as math;

import 'package:material_ui/material_ui.dart';

import '../theme/tokens/tokens.dart';

/// The cyber app background: the dark-blue gradient with thin light rays
/// coming from the top-left corner (no grid). Put it behind every screen.
class CyberBackground extends StatelessWidget {
  const CyberBackground({super.key, required this.child});

  final Widget child;

  @override
  Widget build(BuildContext context) {
    return DecoratedBox(
      decoration: const BoxDecoration(gradient: Tokens.gradientBackground),
      child: Stack(
        fit: StackFit.expand,
        children: [
          const IgnorePointer(
            child: RepaintBoundary(child: CustomPaint(painter: LightRaysPainter())),
          ),
          child,
        ],
      ),
    );
  }
}

/// Paints [Tokens.effectRaysGlow] and [Tokens.effectRaysBeams], faded out by
/// [Tokens.effectRaysFade]. Beam angles are CSS conic angles (0° = up,
/// clockwise); Flutter's sweep starts at 3 o'clock, hence the −90°.
class LightRaysPainter extends CustomPainter {
  const LightRaysPainter();

  static double _rad(double deg) => deg * math.pi / 180;

  @override
  void paint(Canvas canvas, Size size) {
    if (size.isEmpty) return;
    final rect = Offset.zero & size;

    const glow = Tokens.effectRaysGlow;
    canvas.drawRect(
      rect,
      Paint()
        ..shader = RadialGradient(
          colors: [glow.color, glow.mid, glow.mid.withValues(alpha: 0)],
          stops: [0, glow.midRadius / glow.radius, 1],
        ).createShader(Rect.fromCircle(center: glow.origin, radius: glow.radius)),
    );

    const beams = Tokens.effectRaysBeams;
    final colors = <Color>[];
    final stops = <double>[];
    for (final b in beams.beams) {
      final mid = _rad(b.angle - 90);
      final half = _rad(b.spread / 2);
      final on = beams.color.withValues(alpha: b.opacity);
      final off = beams.color.withValues(alpha: 0);
      for (final (angle, color) in [(mid - half, off), (mid, on), (mid + half, off)]) {
        colors.add(color);
        stops.add((angle % (2 * math.pi)) / (2 * math.pi));
      }
    }

    const fade = Tokens.effectRaysFade;
    final far = fade.stops.last;
    canvas.saveLayer(rect, Paint());
    canvas.drawRect(
      rect,
      Paint()
        ..shader = SweepGradient(
          colors: colors,
          stops: stops,
        ).createShader(Rect.fromCircle(center: beams.origin, radius: far)),
    );
    canvas.drawRect(
      rect,
      Paint()
        ..blendMode = BlendMode.dstIn
        ..shader = RadialGradient(
          colors: const [
            Color(0xFFFFFFFF),
            Color(0xFFFFFFFF),
            Color(0x80FFFFFF),
            Color(0x00FFFFFF),
          ],
          stops: [0, fade.stops[0] / far, fade.stops[1] / far, 1],
        ).createShader(Rect.fromCircle(center: fade.origin, radius: far)),
    );
    canvas.restore();
  }

  @override
  bool shouldRepaint(LightRaysPainter oldDelegate) => false;
}
