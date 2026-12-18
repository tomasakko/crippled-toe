# Crippled Toe

*(Say it fast: "crypto".)*

A personal crypto helper: follow your Bitvavo wallet, read the news per coin summarised by an LLM,
get euro-level suggestions that stay inside your own money rules, and set price alerts.
Personal use and portfolio project.

## Status

Phase 1 (design) is in progress. The core screens are approved and in Figma; design tokens are being finalised.
See [CLAUDE.md](CLAUDE.md) for the full plan of action, decisions and current status.

## Layout

| Folder | What |
|---|---|
| `app/` | Flutter app (phase 2) |
| `backend/` | ASP.NET Core API (phase 2) |
| `design-system/` | Design tokens (DTCG) + Style Dictionary build to CSS / SCSS / Dart, shared with Dragon These Dungeons |
| `tools/llm-test/` | Side-by-side test of shortlisted LLMs on real headlines (needs your own API keys, run locally) |

## Stack

Flutter · Riverpod · Widgetbook · ASP.NET Core · SignalR · Postgres · Firebase Cloud Messaging · GitHub Actions

## Disclaimer

Not financial advice. Suggestions are generated from your own rules and public news, and can be wrong.
