# app/

The Flutter app: Android and desktop (Windows, Linux, macOS) first, web for the CD preview, iOS in phase 9.
Flutter 3.50 (stable). Material comes from the `material_ui` package (decoupled from the framework in 2026).

```sh
flutter pub get
flutter run -d windows        # or: -d linux, -d macos, -d chrome, an Android device
flutter run -d windows --dart-define=DEMO_DATA=true   # sample holdings, no backend needed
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
    portfolio/                  domain (Holding, Portfolio, PortfolioRepository), data (backend API + sample states), presentation
    core/config/app_config.dart API_BASE_URL and DEMO_DATA (--dart-define)
    picks/ alerts/ settings/    placeholder screens until their phase
```

State is Riverpod 3 (plain providers, no code generation). Repositories are interfaces in `domain/` and are
swapped with provider overrides, which is also how the tests inject fakes.

## Design tokens

`lib/core/theme/tokens/` is a formatted copy of `design-system/build-sample/dart/` (`tokens.dart`, `cyber_colors.dart`).
After changing tokens: build them in `design-system/`, then run `tool/sync_tokens.sh`. CI fails when the copy is stale.

Widgets read colours from `AppColors.of(context)`, sizes and effects from `Tokens`. Fonts are bundled in
`assets/fonts/` (SIL Open Font License), so nothing is downloaded at runtime.

## Backend connection

The portfolio comes from the backend's `GET /api/portfolio` (`ApiPortfolioRepository`); exchange keys stay in
the backend. Start it first: `dotnet run --project backend/src/CrippledToe.Api` (http://localhost:5080).
Other address: `--dart-define=API_BASE_URL=http://10.0.2.2:5080` (Android emulator) or your PC's LAN IP (phone).
The screen covers every state: holdings, empty account, cash only, no key yet (with setup steps), key rejected
and backend not running. P&L for 1D / 1W / 1Y is the value change of what you hold now.

## Widgetbook

`widgetbook/` is the component library: a separate Flutter package that depends on the app, so it never ships in
the app. Every use case renders on the real cyber theme, fonts and background, with a phone and desktop viewport.

```sh
cd widgetbook
flutter pub get
flutter run -d chrome          # or: flutter build web (deployed in phase 7)
flutter test                   # opens every use case; CI runs this
```

Add a use case for each new component in `widgetbook/lib/use_cases/` (one file per feature).
