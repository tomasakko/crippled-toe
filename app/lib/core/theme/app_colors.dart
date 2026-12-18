import 'package:material_ui/material_ui.dart';

import 'tokens/cyber_colors.dart';

/// The 27 semantic colours that every design-system theme defines
/// (see `design-system/tokens/themes/`). Widgets read colours from here,
/// never from a theme's palette directly, so a theme switch is one line.
///
/// ```dart
/// final colors = AppColors.of(context);
/// Text('+4.2%', style: TextStyle(color: colors.gain));
/// ```
@immutable
class AppColors extends ThemeExtension<AppColors> {
  const AppColors({
    required this.bg,
    required this.surface,
    required this.surfaceSolid,
    required this.highlight,
    required this.field,
    required this.fieldText,
    required this.fieldHover,
    required this.fieldBorder,
    required this.text,
    required this.textSecondary,
    required this.textMuted,
    required this.placeholder,
    required this.accent,
    required this.accentAlt,
    required this.onAccent,
    required this.nav,
    required this.track,
    required this.gain,
    required this.gainBg,
    required this.loss,
    required this.lossBg,
    required this.warning,
    required this.warningBg,
    required this.error,
    required this.danger,
    required this.scrim,
    required this.focus,
  });

  /// Crippled Toe's sleek cyberpunk theme.
  static const cyber = AppColors(
    bg: CyberColors.colorBg,
    surface: CyberColors.colorSurface,
    surfaceSolid: CyberColors.colorSurfaceSolid,
    highlight: CyberColors.colorHighlight,
    field: CyberColors.colorField,
    fieldText: CyberColors.colorFieldText,
    fieldHover: CyberColors.colorFieldHover,
    fieldBorder: CyberColors.colorFieldBorder,
    text: CyberColors.colorText,
    textSecondary: CyberColors.colorTextSecondary,
    textMuted: CyberColors.colorTextMuted,
    placeholder: CyberColors.colorPlaceholder,
    accent: CyberColors.colorAccent,
    accentAlt: CyberColors.colorAccentAlt,
    onAccent: CyberColors.colorOnAccent,
    nav: CyberColors.colorNav,
    track: CyberColors.colorTrack,
    gain: CyberColors.colorGain,
    gainBg: CyberColors.colorGainBg,
    loss: CyberColors.colorLoss,
    lossBg: CyberColors.colorLossBg,
    warning: CyberColors.colorWarning,
    warningBg: CyberColors.colorWarningBg,
    error: CyberColors.colorError,
    danger: CyberColors.colorDanger,
    scrim: CyberColors.colorScrim,
    focus: CyberColors.colorFocus,
  );

  /// The colours of the nearest [Theme]. Throws if the theme has no
  /// [AppColors] extension, which is a setup bug.
  static AppColors of(BuildContext context) => Theme.of(context).extension<AppColors>()!;

  final Color bg;
  final Color surface;
  final Color surfaceSolid;
  final Color highlight;
  final Color field;
  final Color fieldText;
  final Color fieldHover;
  final Color fieldBorder;
  final Color text;
  final Color textSecondary;
  final Color textMuted;
  final Color placeholder;
  final Color accent;
  final Color accentAlt;
  final Color onAccent;
  final Color nav;
  final Color track;
  final Color gain;
  final Color gainBg;
  final Color loss;
  final Color lossBg;
  final Color warning;
  final Color warningBg;
  final Color error;
  final Color danger;
  final Color scrim;
  final Color focus;

  @override
  AppColors copyWith({
    Color? bg,
    Color? surface,
    Color? surfaceSolid,
    Color? highlight,
    Color? field,
    Color? fieldText,
    Color? fieldHover,
    Color? fieldBorder,
    Color? text,
    Color? textSecondary,
    Color? textMuted,
    Color? placeholder,
    Color? accent,
    Color? accentAlt,
    Color? onAccent,
    Color? nav,
    Color? track,
    Color? gain,
    Color? gainBg,
    Color? loss,
    Color? lossBg,
    Color? warning,
    Color? warningBg,
    Color? error,
    Color? danger,
    Color? scrim,
    Color? focus,
  }) {
    return AppColors(
      bg: bg ?? this.bg,
      surface: surface ?? this.surface,
      surfaceSolid: surfaceSolid ?? this.surfaceSolid,
      highlight: highlight ?? this.highlight,
      field: field ?? this.field,
      fieldText: fieldText ?? this.fieldText,
      fieldHover: fieldHover ?? this.fieldHover,
      fieldBorder: fieldBorder ?? this.fieldBorder,
      text: text ?? this.text,
      textSecondary: textSecondary ?? this.textSecondary,
      textMuted: textMuted ?? this.textMuted,
      placeholder: placeholder ?? this.placeholder,
      accent: accent ?? this.accent,
      accentAlt: accentAlt ?? this.accentAlt,
      onAccent: onAccent ?? this.onAccent,
      nav: nav ?? this.nav,
      track: track ?? this.track,
      gain: gain ?? this.gain,
      gainBg: gainBg ?? this.gainBg,
      loss: loss ?? this.loss,
      lossBg: lossBg ?? this.lossBg,
      warning: warning ?? this.warning,
      warningBg: warningBg ?? this.warningBg,
      error: error ?? this.error,
      danger: danger ?? this.danger,
      scrim: scrim ?? this.scrim,
      focus: focus ?? this.focus,
    );
  }

  @override
  AppColors lerp(AppColors? other, double t) {
    if (other == null) return this;
    return AppColors(
      bg: Color.lerp(bg, other.bg, t)!,
      surface: Color.lerp(surface, other.surface, t)!,
      surfaceSolid: Color.lerp(surfaceSolid, other.surfaceSolid, t)!,
      highlight: Color.lerp(highlight, other.highlight, t)!,
      field: Color.lerp(field, other.field, t)!,
      fieldText: Color.lerp(fieldText, other.fieldText, t)!,
      fieldHover: Color.lerp(fieldHover, other.fieldHover, t)!,
      fieldBorder: Color.lerp(fieldBorder, other.fieldBorder, t)!,
      text: Color.lerp(text, other.text, t)!,
      textSecondary: Color.lerp(textSecondary, other.textSecondary, t)!,
      textMuted: Color.lerp(textMuted, other.textMuted, t)!,
      placeholder: Color.lerp(placeholder, other.placeholder, t)!,
      accent: Color.lerp(accent, other.accent, t)!,
      accentAlt: Color.lerp(accentAlt, other.accentAlt, t)!,
      onAccent: Color.lerp(onAccent, other.onAccent, t)!,
      nav: Color.lerp(nav, other.nav, t)!,
      track: Color.lerp(track, other.track, t)!,
      gain: Color.lerp(gain, other.gain, t)!,
      gainBg: Color.lerp(gainBg, other.gainBg, t)!,
      loss: Color.lerp(loss, other.loss, t)!,
      lossBg: Color.lerp(lossBg, other.lossBg, t)!,
      warning: Color.lerp(warning, other.warning, t)!,
      warningBg: Color.lerp(warningBg, other.warningBg, t)!,
      error: Color.lerp(error, other.error, t)!,
      danger: Color.lerp(danger, other.danger, t)!,
      scrim: Color.lerp(scrim, other.scrim, t)!,
      focus: Color.lerp(focus, other.focus, t)!,
    );
  }
}
