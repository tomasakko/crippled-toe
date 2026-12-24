# app/

The Flutter app: Android and desktop (Windows, Linux, macOS) first, web for an iPad or iPhone Home Screen (served by the
backend) and the CD preview, native iOS in phase 9.
Flutter 3.50 (stable). Material comes from the `material_ui` package (decoupled from the framework in 2026).

```sh
flutter pub get
flutter run -d windows        # or: -d linux, -d macos, -d chrome, an Android device
flutter run -d windows --dart-define=DEMO_DATA=true   # demo: made-up wallet, news and prices, no backend needed
flutter run -d windows --dart-define=RECOMMENDATIONS=false   # information-only: no Picks tab or euro amounts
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
    theme/coin_colors.dart      coin brand colours, then chart series in fixed order
    api/backend_client.dart     one HTTP client for the backend; "backend not running" becomes BackendUnavailableException
    widgets/                    app-only widgets (CoinBadge, PlaceholderScreen); shared ones come from suite_ui
    layout/app_shell.dart       bottom nav on phones, side nav from 840 px wide
    router/app_router.dart      go_router, one branch per tab: Portfolio, Picks, Alerts, Settings
    format/                     euro and % formatting (gain/loss always with ▲▼ and a sign)
  features/
    portfolio/                  domain (Holding, Portfolio, PortfolioRepository), data (backend API + sample states), presentation
    news/                       per-coin news and AI take: domain (CoinNews), data (backend API + samples), the news sheet
    alerts/                     price alerts: domain (PriceAlert), data (backend API, samples, fired alerts from the hub,
                                push registration), the Alerts screen and AlertListener (in-app notice when one fires)
    guide/                      the step-by-step guides on a first visit (app tour, alerts guide) and which were seen
    core/config/app_config.dart API_BASE_URL, DEMO_DATA and RECOMMENDATIONS (--dart-define)
    picks/ settings/            placeholder screens until their phase
```

State is Riverpod 3 (plain providers, no code generation). Repositories are interfaces in `domain/` and are
swapped with provider overrides, which is also how the tests inject fakes.

## Push in a web app (iPad, iPhone, browsers)

`features/alerts/data/web_push/` asks permission and subscribes; `web/push-worker.js` shows the alert while the app is
closed. `web/flutter_bootstrap.js` leaves out Flutter's own retired service worker, which would remove ours.

## Push notifications (Android)

`packages/android_push` is a small Android-only plugin that gives the app its FCM token. It replaces the official
`firebase_messaging`, whose `firebase_core` dependency also builds for Windows and downloads the ~960 MB Firebase C++ SDK
on every clean Windows build. Firebase starts from `android/app/google-services.json` (git-ignored; steps in
`backend/README.md`, "Push on Android"). Without that file the app builds and runs as before, and alerts only show in
the open app. Desktop gets fired alerts over the price hub instead.

## Design tokens and shared components: the app suite

Tokens, the theme and the shared widgets come from the app suite
([`tomasakko/app-suite`](https://github.com/tomasakko/app-suite), package `suite_ui`, pinned to a release tag in
`pubspec.yaml`). One import gives everything: `import 'package:suite_ui/suite_ui.dart';`

- `SuiteTheme.cyber()`: the `ThemeData` (Silkscreen headings, Chakra Petch for the rest).
- `SuiteColors.of(context)`: the 27 semantic colours. `SuiteStyle.of(context)`: shapes (cut corners), fonts, glow.
- `Tokens` / `CyberTokens`: sizes, effects, coin and chart colours.
- Widgets: `SuiteBackground` (gradient + light rays), `SuitePanel`, `CutCornerBorder`, `SuiteSegmentedControl`,
  `SuiteMessagePanel`, `SuiteCodeBlock`, `SuiteStatusDot`, `SuiteBadge`, `SuiteNotice`, `SuiteIconButton`,
  `showSuiteSheet` + `SuiteSheetHeader`.

To change a token or a shared widget: change it in app-suite, release a new version there, then bump `ref:` here.
To try an unreleased suite change, put a `pubspec_overrides.yaml` (git-ignored) next to `pubspec.yaml` that points
`suite_ui` and `suite_tokens` at a local app-suite checkout with `path:`.

Fonts are bundled in `assets/fonts/` (SIL Open Font License), so nothing is downloaded at runtime.

## Backend connection

The portfolio comes from the backend's `GET /api/portfolio` (`ApiPortfolioRepository`); exchange keys stay in
the backend: the connect form sends a key once to `PUT /api/exchanges/bitvavo/credentials` and keeps
nothing. Start it first: `dotnet run --project backend/src/CrippledToe.Api` (http://localhost:5080).
Other address: `--dart-define=API_BASE_URL=http://10.0.2.2:5080` (Android emulator). A phone on your network can't reach
it yet: the backend only answers on this machine until it gets authentication (phase 7).
The screen covers every state: holdings, empty account, cash only, no key yet (setup steps and a form to paste the key), key rejected (form for a new key)
and backend not running. P&L for 1D / 1W / 1Y is the value change of what you hold now.
Each coin row has a price line for the selected period, and a tap opens the coin's price chart with 1D / 1W / 1M / 1Y
(`GET /api/prices/history`, `priceHistoryProvider`, `price_chart_sheet.dart`).

**Live prices (phase 4):** `livePricesProvider` watches the coins on screen through the backend's SignalR hub
(`SignalRLivePriceSource`, `/hubs/prices`, retries forever) and applies them to the fetched portfolio at most every
500 ms, so a burst of ticks costs one rebuild. 1D comes from Bitvavo; 1W and 1Y are measured again from the same start
price. A **LIVE** badge shows next to the sync status while prices stream in. Demo mode (`DEMO_DATA=true`) uses
`SimulatedLivePriceSource`. To try it with real prices but sample coins, start the backend with
`--Exchanges:Demo:Enabled=true` (see backend/README.md).

**News per coin (phase 5):** every coin row has a news button. It opens the coin's news as a bottom sheet on phones
and a side panel on desktop (`showCoinNews`, built on the suite's `showSuiteSheet`): the AI take (sentiment badge,
summary, where sources disagree, "not financial advice") and the numbered articles, which open in the browser. Only
http(s) links from the feeds are kept. Without an Anthropic key on the backend the sheet shows the command to add
one; the articles still show. Demo mode uses `SampleNewsRepository` (headlines marked "[Sample]"); with the backend,
`--Takes:Source=Demo` gives a fake take on real headlines.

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
