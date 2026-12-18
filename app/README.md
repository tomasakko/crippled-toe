# app/

The Flutter app: Android and desktop (Windows, Linux, macOS) first, web for the CD preview, iOS in phase 9.
Flutter 3.50 (stable). Material comes from the `material_ui` package (decoupled from the framework in 2026).

```sh
flutter pub get
flutter run -d windows        # or: -d linux, -d macos, -d chrome, an Android device
flutter test
flutter analyze
dart format lib test
```

## Structure

Feature-first, with `data / domain / presentation` per feature:

```
lib/
  main.dart, app.dart           ProviderScope + MaterialApp.router
  core/
    theme/tokens/               design tokens, GENERATED: copied from ../design-system by tool/sync_tokens.sh
    theme/app_colors.dart       ThemeExtension with the 27 semantic colours (AppColors.of(context))
    theme/app_theme.dart        ThemeData from the tokens (Silkscreen headings, Chakra Petch for the rest)
    theme/coin_colors.dart      coin brand colours, then chart series in fixed order
    widgets/                    CyberBackground (gradient + light rays), CyberPanel, CutCornerBorder
    layout/app_shell.dart       bottom nav on phones, side nav from 840 px wide
    router/app_router.dart      go_router, one branch per tab: Portfolio, Picks, Alerts, Settings
    format/                     euro and % formatting (gain/loss always with ▲▼ and a sign)
  features/
    portfolio/                  domain (Holding, PortfolioRepository), data (sample data until phase 3), presentation
    picks/ alerts/ settings/    placeholder screens until their phase
```

State is Riverpod 3 (plain providers, no code generation). Repositories are interfaces in `domain/` and are
swapped with provider overrides, which is also how the tests inject fakes.

## Design tokens

`lib/core/theme/tokens/` is a formatted copy of `design-system/build-sample/dart/` (`tokens.dart`, `cyber_colors.dart`).
After changing tokens: build them in `design-system/`, then run `tool/sync_tokens.sh`. CI fails when the copy is stale.

Widgets read colours from `AppColors.of(context)`, sizes and effects from `Tokens`. Fonts are bundled in
`assets/fonts/` (SIL Open Font License), so nothing is downloaded at runtime.

Widgetbook comes with phase 3, alongside the first real components.
