# CLAUDE.md: Crippled Toe (Crypto-Helper)

This file is the leading guide for all work on this project. Read it before you start any task, follow the plan of action below, and keep the **Current status** section up to date when a phase or decision changes.

> Plan of action written 30 Nov 2026, shared in the project chat on 4 Dec 2026 (owner: Toma). Status updated 23 Dec 2026 (own server).

---

## Goal

An app that tracks your crypto wallet and shows relevant news, analysis and alerts per coin. For personal use and as a portfolio project. ("Crippled Toe" is a pun on "crypto".)

## Features

- **Wallet connection:** Bitvavo via a read-only API key (view access). Later Kraken, Coinbase and public wallet addresses.
- **News per coin:** standard news sources plus Reddit and YouTube, filtered and summarized by an LLM.
- **Recommendations:** concrete down to euros ("articles X, Y and Z point to growth of coin A; put €N into A"). The amount follows from your own rules (budget, max % per coin, risk profile) and the strength of the signal. Every recommendation shows sources, confidence and counterarguments, and is logged so its accuracy can be measured afterwards. Even without holdings the app gives recommendations: which coins and amounts you could start with within your budget.
- **Price alerts:** a notification when a coin reaches a set price.

## Tech stack

| Part | Choice |
|---|---|
| App | Flutter, Android and desktop first, then iOS |
| State management | Riverpod |
| Architecture | Feature-first, data / domain / presentation per feature |
| Component library | Widgetbook, based on Figma designs and design tokens |
| Backend | ASP.NET Core |
| Real-time | SignalR |
| Database | Postgres |
| Exchange | Bitvavo (view access only, IP whitelist) |
| Push notifications | Firebase Cloud Messaging (Android), web push (iPad, browsers) |
| CI/CD | GitHub Actions |

## Phases

1. **Design:** style guide and core screens per platform in Figma; define design tokens.
2. **Foundation:** set up Flutter and ASP.NET Core projects, CI with GitHub Actions (format, analyze, test), branch protection on main.
3. **Portfolio:** Bitvavo connection and holdings overview. Widgetbook grows alongside.
4. **Real-time:** live prices via SignalR.
5. **News:** first news source + LLM summary per coin.
6. **Alerts:** price alerts with push notifications via FCM.
7. **CD:** automatically build and deploy APK, web version and Widgetbook.
8. **Expand:** Reddit and YouTube as sources, recommendations.
9. **iOS:** build via Codemagic or macOS runners.

## Open items

- [x] News sources: free-first plan decided 17 Dec 2026 (RSS feeds + Google News RSS, optional NewsData.io free; see Decisions). Reddit and YouTube checked 20 Dec 2026 (phase 8): Reddit is out (RSS feeds stopped 13 Nov 2026, no new public API apps since 31 Oct 2026, public Data API ends March 2027); as the free stand-in the reader follows the Lemmy communities c/cryptocurrency and c/bitcoin on lemmy.world (open Reddit-like forum with RSS; quiet, a few posts a week; Toma asked 20 Dec), plus the busier official coin forums (Delving Bitcoin, Ethereum Research, Solana and Cardano forums, newest 5 topics each) and Hacker News stories per coin via its free Algolia API (Toma said yes 20 Dec; Stocktwits skipped because its terms forbid automated reading; Reddit's paid API is apply-only, about $0.24 per 1,000 calls); YouTube comes in through its free public channel feeds (no key, no quota), fine for a personal reader like any feed app. Before a public release, switch to the official YouTube Data API (free, 10,000 units a day with a key).
- [x] Choose an LLM: **Claude Haiku 5.5** (`claude-haiku-5-5`, low effort), picked by Toma 18 Dec 2026 after the side-by-side test (see "LLM shortlist" under Decisions). About €1–2 a month for the MVP. Gemini 3.5 Flash-Lite (free tier) is the fallback.
- [x] Define the money rules behind the suggested € amount. Decided 17 Dec 2026, see "Money rules" under Decisions.

**Note for a public release:** concrete recommendations ("put €N into coin A") count as licensed advice under MiCA. If the app ever goes public, it runs in the information-only mode (built 21 Dec 2026): backend `Recommendations:Enabled=false` and/or app build `--dart-define=RECOMMENDATIONS=false` (release workflow: repository variable `RECOMMENDATIONS=false`).

---

## Current status (23 Dec 2026)

**Phase 1 (Design) is done (18 Dec 2026). Phase 2 (Foundation) is done (18 Dec 2026); branch protection is not possible yet (see below). Phase 3 (Portfolio) is done (19 Dec 2026, merged via PR #5); a live check with Toma's view-only Bitvavo key is still to do. Phase 4 (Real-time) is done (19 Dec 2026, PR #10). Phase 5 (News) is built (19 Dec 2026, PR #11); a first run with Toma's own Anthropic key is still to do. Phase 6 (Alerts) is done (20 Dec 2026, PR #12); push needs Toma's free Firebase project. Phase 7 (CD + login) is done (20 Dec 2026, PR #13). Phase 8 (YouTube news + picks) is done (20 Dec 2026, PR #14).**

- **Portfolio overview: done**, in a sleek cyberpunk style that Toma approved.
  - Design canvas: https://claude.ai/artifact/93Joho6yxw4ExjUZBv9fW1
  - Figma file "Crippled Toe – Portfolio overview": https://www.figma.com/design/voWHYxMg9blkSAqeLnqSYS (updated 17 Dec: all cyberpunk screens, first non-cyberpunk version removed from Figma and the canvas). Row 1: Portfolio overview 6:2, Coin news sheet 6:162. Row 2: Coin detail 8:23, Picks 8:121, Alerts 9:2, Settings 9:97. Row 3: setup flow 9:233, 9:264, 9:303, 9:354, 9:410, 9:472.
  - Contents: P&L headline, donut chart, coin list with 1D/1W/1Y and change. No news or signals strip. A per-coin news button opens recent news, an LLM take and a suggested € amount.
- **Other core screens: approved by Toma 17 Dec, in Figma** (same canvas, row "Core screens"): coin detail (price chart 1D/1W/1M/1Y, your position, AI take), Picks (recommendations with budget, confidence, counterpoint, sources; "Start with" for coins you don't hold), price alerts (active/triggered, on/off switches, new-alert form), settings (exchanges with Kraken/Coinbase marked Soon, money rules, notifications). Bottom nav now has 4 tabs: Portfolio, Picks, Alerts, Settings. In Figma since 17 Dec, together with the setup flow.
- **Desktop designs: approved by Toma 18 Dec, in Figma** (rows at y=3200 to 6300 under the mobile screens) (same canvas, rows "Desktop" and "Desktop setup", 1440x900): side nav instead of bottom nav, coin news as a side panel next to the coin table, wider coin detail chart, picks side by side, alerts list with the new-alert form beside it, settings in two columns, setup as a two-pane screen.
- **Setup flow (money rules): drafted 17 Dec** on the same canvas, row "Setup: money rules" (welcome, profile, budget, spread, safety brakes, summary).
- **Design tokens: done 18 Dec 2026**, merged into `main` via PR #1 (cyber theme, validated chart series, same 27 semantic colours in all 4 themes, typed Flutter output). Since 19 Dec 2026 the tokens live in the app suite repo (see Decisions). **Phase 1 (Design) is done.** Next: phase 2 (foundation).
- **Phase 2 (Foundation): done 18 Dec 2026** via PR #4 (CI green on all three jobs).
  - `app/`: Flutter 3.50 (stable; Material now comes from the `material_ui` package), platforms Android, Windows, Linux, macOS and web. Riverpod 3 (plain providers, no codegen), go_router with one branch per tab, feature-first `data / domain / presentation`. Cyber theme from the design tokens: `AppColors` ThemeExtension (27 semantic colours), `AppTheme.cyber()`, bundled Silkscreen + Chakra Petch, light-rays background, cut-corner panels, coin colours. Adaptive shell: bottom nav on phones, side nav from 840 px. Portfolio skeleton on sample data behind a `PortfolioRepository` interface (Bitvavo comes in phase 3); Picks, Alerts and Settings are placeholders. 12 tests. (19 Dec: theme, tokens and shared widgets now come from the app suite's `suite_ui` package; see Decisions.) See `app/README.md`.
  - `backend/`: `CrippledToe.Api` (ASP.NET Core minimal APIs, .NET 10) next to the news reader: `/health`, `/api/info`, OpenAPI in Development, problem details, news reader registered. API tests with `WebApplicationFactory`. See `backend/README.md`.
  - CI: `.github/workflows/ci.yml` runs on every push to `main` and every PR, only for the parts that changed (since 23 Dec, see "Build minutes"). Jobs `app` (`dart format`, `flutter analyze`, `flutter test`, Widgetbook) and `backend` (`dotnet format`, Release build with warnings as errors, `dotnet test`). The `design-system` job moved to the app suite repo (19 Dec).
  - **Branch protection on main: not possible yet.** GitHub only offers branch protection and rulesets on private repos with GitHub Pro (checked 18 Dec: "Upgrade to GitHub Pro or make this repository public"). Options: upgrade to Pro, make the repo public, or skip it. When enabled: require the `app` and `backend` checks, block force pushes and deletion, no required reviews.
  - Not in phase 2 on purpose: Widgetbook (phase 3, with the first real components), Postgres (when the first data needs storing), SignalR (phase 4).
- **Phase 3 (Portfolio): done 19 Dec 2026** via PR #5 (CI green on all three jobs).
  - Backend `src/CrippledToe.Portfolio`: `IExchangeConnector` (Bitvavo first: signed `/balance` + `/stakingBalance` with a View-only key), `IPriceSource` (Bitvavo public data: 24h tickers, daily candles for 1W/1Y, asset names, cached), `PortfolioService` merging coins across exchanges. `GET /api/portfolio` returns holdings, euro cash, total and each exchange's state (`notConfigured`, `connected`, `error` with a readable reason). 15 new tests; price source checked live.
  - Key storage: .NET user secrets on Toma's PC (`Exchanges:Bitvavo:ApiKey` / `ApiSecret`), env vars on a server. Never in the repo or the app. Steps in `backend/README.md` and in the app's "Connect Bitvavo" panel. IP whitelist: the own server's IP (see 23 Dec below).
  - App: the portfolio screen now reads the backend (`ApiPortfolioRepository`, `API_BASE_URL`), built to the approved design: P&L headline with 1D/1W/1Y toggle, donut with total, coin rows tinted per coin, euro cash row; desktop puts headline and donut side by side. States: holdings, empty account (Toma's case: "Your wallet is empty" with a link to Picks), cash only, no key yet (setup steps), key rejected, backend not running. `--dart-define=DEMO_DATA=true` shows sample holdings. 32 app tests.
  - P&L per period = value change of the coins held now (no buys/sells in the period counted). Average buy price and total P&L from `/account/history` wait until Toma has real trades to check the fields against.
  - Widgetbook: `app/widgetbook/` (separate package, web), 8 components / 13 use cases on the real theme, fonts and background, phone and desktop viewports; a test opens every use case and CI runs it.
  - Not in phase 3: the per-coin news button (phase 5), live prices (phase 4).
  - **Key entry in the app (19 Dec 2026, Toma asked; merged via PR #8):** the Connect Bitvavo panel is a form for the key and secret, so no terminal is needed. The backend checks the key with Bitvavo, then stores it encrypted with ASP.NET Core Data Protection (DPAPI on Windows) in `%LOCALAPPDATA%\CrippledToe`; the app never keeps it. A key entered in the app wins over user secrets. A rejected key gets a "new key" form. The key endpoints have no login, so add auth before the backend leaves localhost (phase 7).
- **App suite (19 Dec 2026):** design tokens and shared components moved to `tomasakko/app-suite` (see Decisions); the app now uses its `suite_ui` package. Not a phase of this plan; asked by Toma.
- **Code review (19 Dec 2026, Toma asked):** the `crippled-toe-code-review` skill ran over all code; fixes in PR #9 (rate limiting, security headers, AllowedHosts, feed size cap, tokens and suite components everywhere, shared formatting). It now runs before every push. Open: API and hub authentication (phase 7).
- **Phase 4 (Real-time): done 19 Dec 2026** via PR #10. The backend keeps one connection to Bitvavo's public WebSocket (`ticker24h`) for exactly the coins any app watches, and pushes changes over SignalR (`/hubs/prices`). The app applies live prices at most every 500 ms and shows a LIVE badge. `LivePrices:Source=Simulated` gives a random walk; **demo wallet** (`Exchanges:Demo:Enabled=true`) shows sample coins at real prices, since Toma's Bitvavo account is empty.
- **Phase 5 (News): built 19 Dec 2026** (PR #11). `GET /api/news/{symbol}` reads the free news reader, then Claude Haiku 5.5 (low effort, structured output) writes a take: summary, sentiment, where sources disagree; articles are untrusted input. Cached 15 min per coin, re-asked only when articles change. Key: `dotnet user-secrets set "Anthropic:ApiKey" "<key>"` in `backend/src/CrippledToe.Api`; without it the articles still show with setup steps. `Takes:Source=Demo` fakes the take. App: a news button per coin row opens a bottom sheet (phone) or side panel (desktop). Screenshots: `/mnt/project-files/screenshots/phase5/`. Not yet: the suggested € amount (phase 8, with the money rules), scheduled refresh and storage (with Postgres).
- **Phase 6 (Alerts): done 20 Dec 2026** via PR #12 (Toma asked for phases 6, 7 and 8 on 20 Dec).
  - Backend `src/CrippledToe.Alerts`: alerts in `alerts.json` in the data folder (`src/CrippledToe.Core`: `JsonFile<T>`, shared `Ticker`), `/api/alerts` (list, create, switch on/off, delete), `AlertMonitor` checks armed alerts against live prices every 5 s and fires each once (it then switches off; switching on re-arms). A target the price already passed is refused. Fired alerts go out by FCM push (HTTP v1 API with a service account, `/api/push/devices` for tokens) and by `AlertTriggered` on the price hub to every open app.
  - App: Alerts screen to the approved design (Active / Triggered, coin-tinted rows with "Now €X · N% away", switches, new-alert form with coin chips, Above/Below and price; desktop puts the form beside the list); swipe to delete. An in-app notice shows when an alert fires. Push on Android through a small own plugin `app/packages/android_push`, because `firebase_core` makes every clean Windows build download the ~960 MB Firebase C++ SDK.
  - App suite v0.4.0 (20 Dec): `SuiteSwitch`, `SuiteChoiceChips`, slider and progress themes, switch size tokens. The app pins `v0.5.0` (since 21 Dec: chart size tokens).
  - CI gets an `android` job (`flutter build apk --debug`).
  - **Toma's step for push (free):** create a Firebase project, put `google-services.json` in `app/android/app/`, and set `Push:Fcm:ProjectId` + `Push:Fcm:CredentialsFile` in user secrets (steps in `backend/README.md`). Without it alerts still show in the open app.
- **Phase 7 (CD + login): done 20 Dec 2026** via PR #13.
  - Login: one backend password (`Auth:Password` in user secrets). `POST /api/auth/login` gives a 90-day token (Data Protection, includes a password fingerprint, so a new password signs all devices out). Every endpoint and the hub need it (deny by default) except `/health`, `/api/info`, `/api/auth/*`. Without a password the backend is in setup mode: loopback only. CORS takes extra origins from `Cors:Origins`.
  - App: Settings › Backend (server address, sign in/out); the token lives in flutter_secure_storage, the address in shared_preferences; a 401 shows "sign in under Settings". Release APK now has the INTERNET permission and allows plain http (home network backend; the own server uses https).
  - `.github/workflows/release.yml`: once a night when the app or backend changed, or by hand (since 23 Dec; before that on every main push), builds the release APK (obfuscated), the web version with Widgetbook under `/widgetbook/`, and the backend (win-x64, linux-x64), and publishes them as GitHub Release `v0.1.<run>`. Optional free extras by secret: push config, a fixed signing key, Firebase Hosting deploy (see docs/running.md "Releases").
  - Not done on purpose: a hosted backend (since 23 Dec: own server, see below), Postgres (JSON files still enough for one user).
- **Phase 8 (Expand): done 20 Dec 2026** via PR #14.
  - News: five YouTube channels (Coin Bureau, Benjamin Cowen, Bankless, The Defiant, Altcoin Daily) through their free channel feeds; downloaded feeds are reused for 5 minutes, so several coins in a row don't re-download every feed. Reddit is not possible (see Open items).
  - Backend `src/CrippledToe.Picks`: money rules with the Starter and Risk taker presets (`GET`/`PUT /api/rules`, stored in `rules.json`), the picks engine (`GET /api/picks`) and the pick log (`GET /api/picks/history`, judged after 7 and 30 days). Amounts always stay inside the rules: positive news gets up to *max per suggestion* scaled by confidence, negative news means hold, steady buying buys Bitcoin and Ethereum whatever the news, then cool-down, max per coin, the big/small split and the smallest buy cap it; the total never passes the budget. Each pick has the take as reason, the rule that set the amount, a counterpoint and up to 3 sources. Details: `backend/README.md`.
  - App: Picks screen to the approved design (budget, "For your coins", "Start with", confidence, sources, track record), the six-step money rules setup (welcome, profile, budget, spread, safety brakes, summary), money rules in Settings, and the suggested € amount in the coin news sheet. Demo mode shows sample picks. Screenshots: `/mnt/project-files/screenshots/phase8/`.
  - **Picks follow real buys (20 Dec 2026, Toma asked):** euros spent on buys this budget period (Bitvavo `/account/history?type=buy`, euros sent plus euro fees, from the 1st of the month or Monday, backend's local time) come off the budget, the big/small pools and steady buying; max per coin counts the money in coins plus what is left. Picks show "suggested of €X left", what was bought and the euro cash, and warn when the picks need a deposit. The picks cache resets when coins, cash or buys change, and the app fetches picks again when the wallet changes. Coins you don't hold always show under "Start with": a buy, or "Not now" at €0 with why (mixed/negative news or a rule); 11 known coins are watched (Chainlink, Hedera, Litecoin and Sui added 20 Dec), and picks warn when there's no Anthropic key (no takes means no new-coin ideas).
  - **Linked takes (21 Dec 2026, Toma asked):** the take also returns `links` (exact words of the summary + article number; kept only when the words are in the summary and the article exists), `upsides` and `downsides` (up to 3 each, with article numbers). The app underlines linked words in the summary (news sheet and portfolio digest) and opens the article on tap, and shows "Good news" / "Bad news" lists. Picks: mixed news now gets at most the smallest buy, with the good and bad points on the pick card.
  - Portfolio screen: at most 6 rows (coins + cash) before the list scrolls inside, then "News on your coins": the AI take per coin (top 6), or the newest headline without a take, read 2 coins at a time.
- **Postgres storage and background news refresh (21 Dec 2026, Toma asked):** the backend runs its own Postgres 17 (`Database:Mode=Embedded`, default; MysticMind.PostgresEmbed downloads ~25 MB once, data in `%LOCALAPPDATA%\CrippledToe\postgres`), so nothing to install and `start.bat` works as before. `External` takes your own server (`Database:ConnectionString`), `Files` keeps the old JSON files (tests). Alerts, push devices, money rules and the pick log are JSON rows in `stored_values` (the old files move in on first start); news goes to `news_articles` (kept a year), `coin_news` (latest per coin, so a restart serves news at once) and `coin_takes` (every take, for judging later). If the built-in Postgres can't start on its very first run, the backend falls back to files and says so. `NewsRefresher` reads news for your coins + the well-known ones every 30 min; a new Haiku take only when articles changed and the last take is 6 h old (renumbered for the new article list meanwhile), so about 4 takes a day per coin. Exchange keys stay in their encrypted file.
- **Information-only mode (21 Dec 2026, Toma asked):** for a MiCA-safe public release. Backend `Recommendations:Enabled=false` leaves the picks and rules endpoints out (404) and `/api/info` says `recommendations: false`; the app then hides the Picks tab, the money rules in Settings, the suggested € amount in the news sheet and the "See where to start" button. The app can also be built that way on its own (`--dart-define=RECOMMENDATIONS=false`, or repository variable `RECOMMENDATIONS=false` for the release workflow). News, AI takes (already advice-free), prices and alerts stay. Default stays on for Toma.
  - **Price charts (21 Dec 2026, Toma asked):** every coin row shows a small price line for the selected 1D/1W/1Y (on phones it runs under the row), and tapping a row opens the coin's price chart (sheet on phones, side panel on desktop) with 1D/1W/1M/1Y, high, low, change and drag/hover to read a moment. Backend `GET /api/prices/history?symbols=BTC,ETH&range=1W` (up to 25 coins) from Bitvavo's free public candles (15m/1h/4h/1d, cached 1/5/15/30 min; the year chart reuses the daily candles behind 1W/1Y). App suite v0.5.0 adds the chart size tokens.
- **Phone use (21 Dec 2026, Toma asked):** `start-phone.bat` starts everything with the backend on the home network too. Toma's Firebase project is set up (push key checked with an FCM dry run). Building the APK on Toma's PC needs `JAVA_TOOL_OPTIONS=-Djdk.net.unixdomain.tmpdir=<folder without spaces>`; otherwise Gradle stops with "Unable to establish loopback connection".
- **Second code review (23 Dec 2026, Toma asked):** all backend and app code reviewed with the `crippled-toe-code-review` skill. Main fixes: a failed alert check can't stop the backend, no alerts from stale prices, re-arming an alert the price already passed is refused, steady buying counts per its own week or month, picks never pass the max per suggestion, a stalled news feed times out, `83,250` in the alert form is no longer read as 83.25, a failed alert delete keeps the alert, the LIVE badge goes when the line drops, sign-out stops pushes to that phone. Shared widgets: `LoadErrorPanel`, `SectionHeading`, `PageListView`. Open: branch protection (GitHub Pro).
- **Own server (23 Dec 2026, Toma asked):** the backend can run on a small Linux server, so the app works away from home without the PC. Chosen host: netcup VPS nano (about €3.75 a month, 2 GB, fixed IPv4). `deploy.bat` builds the backend, sends it with the PC's user secrets over SSH and runs `tools/server/install.sh` (systemd service, Caddy with automatic https, firewall, SSH by key only, automatic security updates, back to the previous version when a new one doesn't start). Steps: "Your own server" in `backend/README.md`. Tested on a Debian 13 container; still to do by Toma: order the server, pick a free DuckDNS name, run `deploy.bat`, make a Bitvavo key tied to the server's IP.
- **Wallet history, backups and an honest pick score (23 Dec 2026, first two steps of the [roadmap after the MVP](https://claude.ai/artifact/4qBaqThfcYWGMnD8wdqxSB)):** the backend saves the whole wallet once a day (first reading after midnight, only when every exchange answered; `GET /api/portfolio/history`) and the portfolio screen shows it as "Value over time". It also writes a daily backup zip that restores on any machine (`Backup:Folder` for another disk; no news and no exchange keys in it). Picks are judged once at 7 and once at 30 days, next to the same euros in Bitcoin and Ethereum. The rest of the roadmap waits for Toma's decisions.
- **Portfolio piece (23 Dec 2026, Toma asked):** the README is now a showcase with demo screenshots (`docs/images/`), with `docs/architecture.md` (choices and what they cost) and `docs/running.md` (starting and releasing). Demo mode (`DEMO_DATA=true`) says it is a demo and its picks fit its wallet and rules. The repo stays private until Toma decides.
- **Build minutes (23 Dec 2026):** the repo is private, so GitHub gives $12 of build time a month (about 2,000 Linux minutes) and blocks builds after that when no payment method is set. CI now runs only the changed parts, a push to main skips what its PR already tested, the debug APK is built only when Android code or packages change, and releases are nightly. Want everything checked: run CI by hand (Actions › CI › Run workflow).
- **iPad version (23 Dec 2026, Toma asked for a realistic iOS route and has only an iPad):** the backend serves the web version of the app itself (`wwwroot`, filled by `deploy.bat`), to put on the iPad's Home Screen from Safari: free, no Mac, no Apple membership. Price alerts reach it through web push (`WebPushSender`, own VAPID keys, no setup), and it has its own icon (`docs/images/app-icon.svg`). Steps: "On an iPad or iPhone" in `backend/README.md`. Needs the server or Pi for https. Checked in Chromium at iPad size, with a push accepted by Google's service; not yet on a real iPad. Native iOS (Codemagic, then the €99 a year membership) stays for later: [iOS plan](https://claude.ai/artifact/BvPgp2QgRTaLavy2dcz4Cx).
- Next: phase 9 (native iOS) only when Toma asks. Still open for Toma: a first run with an Anthropic key, the real Bitvavo key, and installing the app on the phone.
- **Code repo:** private `tomasakko/crippled-toe` (created 18 Dec 2026, saved to the project). Keep this file in sync with the repo's copy.

## Decisions since the plan

- **Exchanges:** Bitvavo is the only exchange for the MVP (most Dutch users use it). After the MVP the app **must** expand to other exchanges and platforms (Kraken, Coinbase, public wallet addresses) so non-Bitvavo users can use it too. Design the exchange integration behind an interface from the start so adding exchanges is cheap.
- **Money rules (17 Dec 2026):** the user sets every rule themselves. The app does not impose them.
  - **Onboarding questionnaire** before first use asks for each rule, for example: "What's your budget?", "Do you have a fixed budget, or do you buy at random?", and "Do you budget per month, per week or something else?"
  - **User-set rules:** budget and period, split between core coins and small bets, max per coin, steady buying (DCA), minimum buy, cool-down after big price jumps, and a safety cap.
  - **Two preset profiles** fill in the rules as a starting point, and the user can adjust any of them:
    - **Starter:** new to crypto, careful, a small steady budget. Toma is the first MVP user and fits this profile (about €100–200 a month).
    - **Risk taker:** very experienced, or has money to spare and is happy to go all in and see what happens. Higher limits, looser caps.
  - Recommendations (the suggested € amount) must always stay within the user's own rules.
- **News sources (updated 17 Dec 2026): free first.** Toma's rule: start with free sources, and pay only later, at most **€5 a month**, priced in euros. The first pick (CryptoPanic + CoinGecko APIs) is **dropped for now**: CryptoPanic's API has no free plan (from $199/month, checked on its plans page) and CoinGecko's `/news` endpoint is only on paid plans (from $35/month). No crypto news API found so far fits under €5; the cheapest are around €30/month.
  - **MVP plan (decided by Toma 17 Dec 2026, €0):** the backend reads (1) publisher RSS feeds (Cointelegraph, Decrypt, The Block, CryptoSlate, Cryptonews, U.Today; CoinDesk and Bitcoin Magazine also have feeds) and (2) a Google News RSS search per coin, which also covers mainstream outlets (Reuters, Bloomberg) and small coins. Then it merges, dedupes and tags articles per coin, and hands them to the LLM. Optional third source: NewsData.io free plan (200 credits/day, crypto endpoint, but 12-hour delay and meant for personal projects).
  - Limits: RSS gives titles plus short summaries; Google News RSS gives headlines only and is not an official API (fine for a personal MVP, recheck before any public release).
  - **News reader built 18 Dec 2026** (branch `claude/project-thread-ongfnn`, no PR yet): `backend/src/CrippledToe.News` (.NET 10 class library, `AddNewsReader()` + `INewsReader`), a try-it CLI and 50 tests. 7 publisher feeds + Google News per coin, merged, deduped, coin-tagged, junk filtered. CoinDesk's feed blocks servers (off; its stories come via Google News). Storage and scheduled refresh come with the API in phase 2/5. Details: `backend/README.md`.
- **LLM side-by-side test (17 Dec 2026):** `llm-test/` holds 20 recent headlines each for Bitcoin, Ethereum and Kaspa (`articles.json`) and `run_test.py`, which sends the same prompt to each shortlisted model. It needs the model API keys; results go to `llm-test/results/`.
  - **Results (run 18 Dec 2026 on Toma's PC, 20 headlines each for BTC, ETH, KAS):**
    | Model | Time per coin | Cost per coin | Disagreement flags | Filtering | Notes |
    |---|---|---|---|---|---|
    | Claude Haiku 5.5 | 8–19 s | ~$0.001 | Best: real ones on all 3 coins (e.g. CoinDesk "obituaries are good" vs Bloomberg "50% rout") | Good | Most accurate summaries; pads the list with "disagreements" it admits aren't real. Most output is thinking tokens. |
    | Gemini 3.5 Flash-Lite | 1.5–4 s | ~$0.001 paid, $0 free tier | OK on BTC/ETH, invented one for Kaspa | Called a relevant BTC headline off-topic | Fastest and shortest; wrapped one answer in ```json fences (use JSON mode). |
    | GPT-6 Luna | 7.5–11 s | ~$0.0008 | Missed all for BTC | Called two relevant ETH headlines off-topic | Weakest at the "judge and flag" part. |
    - All three called "Dutch Senate passes tax on unrealized crypto gains" off-topic: tune the prompt so regulation and tax news for the user's country counts as relevant.
    - Real monthly cost at this input size (headlines only, ~1K tokens per call): about €1–2 for any of them.
- **LLM job:** per coin, the model reads the merged articles, summarizes them, judges sentiment (positive / mixed / negative) and flags where sources disagree. Put the LLM behind an interface in the backend so the model can be swapped cheaply.
- **LLM shortlist (prices checked 17 Dec 2026, per 1M tokens input / output):**
  | Model | Provider | Price | Est. MVP cost / month | Notes |
  |---|---|---|---|---|
  | Claude Haiku 5.5 (`claude-haiku-5-5`) | Anthropic | $0.10 / $0.50 | ~$2 | Newest generation of the three; structured JSON output. Run at low effort to keep thinking tokens down. **Chosen by Toma 18 Dec 2026.** |
  | Gemini 3.5 Flash-Lite (`gemini-3.5-flash-lite`) | Google | $0.30 / $2.50 (free tier available) | ~$6 paid, or $0 on the free tier | Gemini 2.5 Flash-Lite ($0.10 / $0.40) is no longer available to new API users (404, found 18 Dec 2026), so 3.5 Flash-Lite replaced it. Free-tier prompts may be used by Google to improve products. |
  | GPT-6 Luna (`gpt-6-luna`) | OpenAI | $0.10 / $0.50 | ~$2 | Batch/flex is 50% off if refreshes don't need to be instant. |
  - Free fallback: Groq's free tier (open models such as GPT OSS 20B, ~1,000 requests/day, not used for training) also covers the MVP volume; paid it's ~$0.075 / $0.30.
  - **Cost assumptions:** 1 user, 10 coins, 4 refreshes a day = ~1,200 calls/month, each ~15 articles (~11K tokens in) and ~600 tokens out = ~13M input + ~0.7M output tokens a month. Only re-summarizing coins with new articles cuts this further.
- **Visual style:** fun and with its own character, not serious. Sleek cyberpunk:
  - Deep dark-blue background with light rays from the top-left corner (no grid background).
  - Neon cyan `#00e5ff` with magenta accents, clipped corners.
  - Gain `#3dffa8`, loss `#ff5c8a`.
  - Coin rows tinted in the coin's brand colour, same colours in the donut: BTC `#f7931a`, ETH `#627eea`, SOL `#9945ff`, ADA `#2a71d0`, XRP `#c9d6ee`.
- **Fonts:** Silkscreen for headings only. Chakra Petch for all other text, numbers included (Silkscreen numbers were hard to read).
- **Chart colours (18 Dec 2026):** coins use their brand colours; other coins and multi-line charts use `color.chart.series-1..6` in fixed order (validated for colour-blind readers on the cyber background), then "Other". Gain/loss never double as series. ETH and SOL brand colours are close, so the donut keeps slice gaps and labels.
- **App suite (19 Dec 2026, Toma):** all of Toma's apps are one suite. The shared design system lives in its own **public** repo [`tomasakko/app-suite`](https://github.com/tomasakko/app-suite) (public by Toma's choice, so installs are free with no tokens):
  - `tokens/`: the design tokens (moved out of this repo's `design-system/`), built to CSS/SCSS/JS (`@tomasakko/suite-tokens`) and Dart (`suite_tokens`). Each theme now also has `font.heading` / `font.text`.
  - `specs/components/`: framework-neutral component specs with a status table per framework.
  - One component library per framework: Flutter `suite_ui` (from Crippled Toe: `SuiteTheme`, `SuiteColors`, `SuiteStyle`, `SuitePanel`, `SuiteBackground`, `CutCornerBorder`), Angular `@tomasakko/suite-ui-angular` (from Dragon These Dungeons: dialogs, dropdown picker, file button, theme menu). React/Vue get their own library later, from the same specs and tokens.
  - Share tokens and specs across frameworks; share components only within one framework. App-specific widgets (coin rows, donut, maps) stay in the apps.
  - Crippled Toe uses `suite_ui` as a git dependency pinned to a release tag (`v0.3.1` since 19 Dec: adds tokens for sizes and breakpoints, segmented control, message panel, code block, status dot, badge, notice, icon button, sheet). Change shared things in app-suite, release, then bump `ref:`.
  - Dragon These Dungeons = GitHub `tomasakko/dndBattlemap` (public), Angular, themes grey/bordeaux/dark-blue.

## Working rules

- Follow the phase order above. Don't start a later phase's work unless Toma asks for it.
- Finish a screen's look and feel before moving to other screens.
- Build designs on the design canvas first. Push to Figma only when Toma is fully happy, in as few calls as possible (Toma is on Figma's free Starter plan with limited MCP calls).
- Work on a branch and merge through a pull request; PRs merge automatically once CI is green (Toma, 18 Dec 2026).
- Communicate in English.
- When a phase finishes, an open item is decided, or the plan changes, update this file.
