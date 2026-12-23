# Crippled Toe

*(Say it fast: "crypto".)*

A personal crypto helper for Android, desktop and the web. It follows your Bitvavo, Kraken and Coinbase wallets live, lets an LLM sum up the
news per coin, suggests buy amounts that stay inside your own money rules, and warns you when a coin hits your price.

![Portfolio on desktop: profit and loss, allocation donut and a list of coins with live prices](docs/images/desktop-portfolio.webp)

| Portfolio | News and AI take | Picks | Price chart |
|---|---|---|---|
| ![Portfolio on a phone](docs/images/phone-portfolio.webp) | ![Bitcoin news with an AI summary, good and bad news](docs/images/phone-news.webp) | ![Suggested amounts within a monthly budget](docs/images/phone-picks.webp) | ![Bitcoin price chart](docs/images/phone-chart.webp) |

*All screenshots show the built-in demo mode: made-up wallet and news, simulated prices.*

## What it does

- **Live portfolio.** Holdings from Bitvavo, Kraken and Coinbase through read-only keys and from your own Bitcoin, Ethereum and Kaspa addresses, with profit and loss over a day, week or year.
  Prices stream in over SignalR.
- **Buys and sells per year**, with the average buy price per coin, and an Excel file for the tax return.
- **News you can check.** Free feeds (publishers, Google News, YouTube, forums) are merged and deduplicated per coin.
  Claude Haiku 5.5 writes a short take, and every linked claim opens the article it came from. It also says where
  sources disagree.
- **Picks inside your rules.** Plain, tested code sets every euro amount from your budget, limits and cool-downs. The
  LLM only judges the news. Each pick shows its counterpoint and is checked after 7 and 30 days, next to simply buying Bitcoin and Ethereum.
- **Price alerts** by push notification and in every open app.
- **Information-only mode** without buy amounts, meant for a public release, where concrete advice falls under the
  EU's MiCA rules.

## How it's built

```mermaid
flowchart LR
  subgraph App["Flutter app: Android, desktop, web"]
    UI[Riverpod · go_router · feature-first]
  end
  subgraph API["ASP.NET Core backend"]
    Portfolio & Live[Live prices] & News & Picks & Alerts
  end
  UI -- "HTTPS + SignalR" --> API
  Portfolio & Live --> Exchanges[(Bitvavo, Kraken, Coinbase and public addresses)]
  News --> Feeds[(RSS and news feeds)]
  News --> Claude[(Claude Haiku 5.5)]
  Alerts --> FCM[(Firebase push)]
  Alerts --> WebPush[(Web push: iPad, browsers)]
  API --> PG[(Postgres)]
  Suite[App suite: tokens and shared widgets] --> UI
```

| Part | Choice |
|---|---|
| App | Flutter, Riverpod, go_router, Widgetbook for every component |
| Backend | ASP.NET Core (.NET 10) minimal APIs, SignalR, a built-in Postgres |
| Design | Figma, then design tokens from the shared [app suite](https://github.com/tomasakko/app-suite) |
| Quality | GitHub Actions: format, analyze and test the changed parts of every pull request, plus an APK build when Android code changes |

The choices behind it, and what they cost, are in **[docs/architecture.md](docs/architecture.md)**.

## Try it

The demo needs only [Flutter](https://docs.flutter.dev/get-started/install), no backend and no keys:

```sh
cd app
flutter run -d chrome --dart-define=DEMO_DATA=true
```

To run the whole thing, see [docs/running.md](docs/running.md).

## Layout

| Folder | What |
|---|---|
| `app/` | Flutter app: Riverpod, go_router, feature-first, cyber theme from the app suite |
| `backend/` | ASP.NET Core API + the free RSS news reader |
| `docs/` | Architecture, and how to run and release it |
| `.github/workflows/` | CI (format, analyze, test, APK build) and the release workflow |
| `tools/start/` | The script behind `start.bat` |
| `tools/release/` | The script behind `phone-updates.bat`: one-time setup of app updates on the phone |
| `tools/llm-test/` | Side-by-side test of shortlisted LLMs on real headlines (needs your own API keys, run locally) |

Design tokens and shared components live in the app suite, [`tomasakko/app-suite`](https://github.com/tomasakko/app-suite),
shared with Dragon These Dungeons and future apps.

[app/README.md](app/README.md) and [backend/README.md](backend/README.md) go into detail; [CLAUDE.md](CLAUDE.md) holds
the plan, the decisions and the current status.

## Built with AI

The code is written together with Claude Code. The plan, the product decisions and the design direction are Toma's;
every change goes through a pull request with automated checks.

## Disclaimer

Not financial advice. Suggestions are generated from your own rules and public news, and can be wrong.
