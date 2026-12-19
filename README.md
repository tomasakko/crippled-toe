# Crippled Toe

*(Say it fast: "crypto".)*

A personal crypto helper: follow your Bitvavo wallet, read the news per coin summarised by an LLM,
get euro-level suggestions that stay inside your own money rules, and set price alerts.
Personal use and portfolio project.

## Status

Phase 1 (design) is done. Phase 2 (foundation) is in place: the Flutter app skeleton, the ASP.NET Core API and CI
(format, analyze and test for the app, backend and design tokens on every push and pull request).
See [CLAUDE.md](CLAUDE.md) for the full plan of action, decisions and current status.

## Layout

| Folder | What |
|---|---|
| `app/` | Flutter app: Riverpod, go_router, feature-first, cyber theme from the app suite |
| `backend/` | ASP.NET Core API + the free RSS news reader |
| `.github/workflows/` | CI: format, analyze, test |
| `tools/llm-test/` | Side-by-side test of shortlisted LLMs on real headlines (needs your own API keys, run locally) |

Design tokens and shared components live in the app suite, [`tomasakko/app-suite`](https://github.com/tomasakko/app-suite),
shared with Dragon These Dungeons and future apps.

## Stack

Flutter · Riverpod · Widgetbook · ASP.NET Core · SignalR · Postgres · Firebase Cloud Messaging · GitHub Actions

## Disclaimer

Not financial advice. Suggestions are generated from your own rules and public news, and can be wrong.
