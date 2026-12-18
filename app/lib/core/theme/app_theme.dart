import 'package:material_ui/material_ui.dart';

import '../widgets/cut_corner_border.dart';
import 'app_colors.dart';
import 'tokens/tokens.dart';

/// Builds the app's [ThemeData] from the design tokens.
///
/// Fonts: Silkscreen for headings only, Chakra Petch for everything else,
/// numbers included (Silkscreen numbers are hard to read).
abstract final class AppTheme {
  static ThemeData cyber() => _build(AppColors.cyber);

  static ThemeData _build(AppColors c) {
    final scheme = ColorScheme.dark(
      primary: c.accent,
      onPrimary: c.onAccent,
      secondary: c.accentAlt,
      onSecondary: c.onAccent,
      error: c.error,
      onError: c.onAccent,
      surface: c.surfaceSolid,
      onSurface: c.text,
      onSurfaceVariant: c.textSecondary,
      outline: c.fieldBorder,
      outlineVariant: c.track,
      scrim: c.scrim,
    );

    TextStyle body(double size, [FontWeight weight = Tokens.fontWeightRegular]) => TextStyle(
      fontFamily: Tokens.fontFamilyBody,
      fontSize: size,
      fontWeight: weight,
      color: c.text,
    );
    TextStyle display(double size) => TextStyle(
      fontFamily: Tokens.fontFamilyDisplay,
      fontSize: size,
      letterSpacing: size * Tokens.fontLetterSpacingNormal,
      color: c.text,
      shadows: const [Tokens.textShadowGlowAccent],
    );

    final textTheme = TextTheme(
      displayLarge: display(Tokens.fontSizeDisplay),
      displayMedium: display(Tokens.fontSizeHero),
      displaySmall: display(Tokens.fontSize2xl),
      headlineLarge: display(Tokens.fontSize2xl),
      headlineMedium: display(Tokens.fontSizeXlPlus),
      headlineSmall: display(Tokens.fontSizeXl),
      titleLarge: body(Tokens.fontSizeLg, Tokens.fontWeightSemibold),
      titleMedium: body(Tokens.fontSizeBody, Tokens.fontWeightSemibold),
      titleSmall: body(Tokens.fontSizeBase, Tokens.fontWeightSemibold),
      bodyLarge: body(Tokens.fontSizeBody),
      bodyMedium: body(Tokens.fontSizeBase),
      bodySmall: body(Tokens.fontSizeSm).copyWith(color: c.textMuted),
      labelLarge: body(Tokens.fontSizeMdPlus, Tokens.fontWeightSemibold),
      labelMedium: body(Tokens.fontSizeSm, Tokens.fontWeightMedium),
      labelSmall: body(Tokens.fontSizeXs, Tokens.fontWeightMedium).copyWith(
        letterSpacing: Tokens.fontSizeXs * Tokens.fontLetterSpacingWider,
        color: c.textMuted,
      ),
    );

    return ThemeData(
      useMaterial3: true,
      brightness: Brightness.dark,
      colorScheme: scheme,
      // The cyber background (gradient + rays) is painted by CyberBackground.
      scaffoldBackgroundColor: Colors.transparent,
      canvasColor: c.bg,
      fontFamily: Tokens.fontFamilyBody,
      textTheme: textTheme,
      extensions: [c],
      dividerTheme: DividerThemeData(color: c.track, thickness: 1, space: 1),
      cardTheme: CardThemeData(
        color: c.surface,
        elevation: 0,
        margin: EdgeInsets.zero,
        shape: const CutCornerBorder(cut: Tokens.cutLg, side: Tokens.borderHairline),
      ),
      filledButtonTheme: FilledButtonThemeData(
        style: FilledButton.styleFrom(
          backgroundColor: c.accent,
          foregroundColor: c.onAccent,
          minimumSize: const Size.fromHeight(Tokens.sizeButtonHeight),
          shape: const CutCornerBorder(cut: Tokens.cutMd),
          textStyle: textTheme.labelLarge,
        ),
      ),
      outlinedButtonTheme: OutlinedButtonThemeData(
        style: OutlinedButton.styleFrom(
          foregroundColor: c.accent,
          minimumSize: const Size.fromHeight(Tokens.sizeButtonHeight),
          shape: const CutCornerBorder(cut: Tokens.cutMd),
          side: Tokens.borderStrong,
          textStyle: textTheme.labelLarge,
        ),
      ),
      inputDecorationTheme: InputDecorationTheme(
        filled: true,
        fillColor: c.field,
        hintStyle: TextStyle(color: c.placeholder),
        enabledBorder: OutlineInputBorder(
          borderRadius: BorderRadius.circular(Tokens.radiusMd),
          borderSide: BorderSide(color: c.fieldBorder),
        ),
        focusedBorder: OutlineInputBorder(
          borderRadius: BorderRadius.circular(Tokens.radiusMd),
          borderSide: BorderSide(color: c.focus),
        ),
      ),
      navigationBarTheme: NavigationBarThemeData(
        backgroundColor: c.nav,
        indicatorColor: c.highlight,
        height: 64,
        labelTextStyle: WidgetStateProperty.resolveWith(
          (states) => body(
            Tokens.fontSizeXs,
            Tokens.fontWeightMedium,
          ).copyWith(color: states.contains(WidgetState.selected) ? c.accent : c.textMuted),
        ),
        iconTheme: WidgetStateProperty.resolveWith(
          (states) =>
              IconThemeData(color: states.contains(WidgetState.selected) ? c.accent : c.textMuted),
        ),
      ),
      navigationRailTheme: NavigationRailThemeData(
        backgroundColor: c.nav,
        indicatorColor: c.highlight,
        selectedIconTheme: IconThemeData(color: c.accent),
        unselectedIconTheme: IconThemeData(color: c.textMuted),
        selectedLabelTextStyle: body(
          Tokens.fontSizeMd,
          Tokens.fontWeightSemibold,
        ).copyWith(color: c.accent),
        unselectedLabelTextStyle: body(Tokens.fontSizeMd).copyWith(color: c.textMuted),
      ),
      appBarTheme: AppBarTheme(
        backgroundColor: Colors.transparent,
        elevation: 0,
        scrolledUnderElevation: 0,
        foregroundColor: c.text,
        titleTextStyle: textTheme.headlineSmall,
      ),
      focusColor: c.highlight,
    );
  }
}
