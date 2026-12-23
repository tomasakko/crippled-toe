# Architecture

A Flutter app talks to one ASP.NET Core backend. The backend holds every key and does all outside calls, so the app
never sees an exchange or LLM key after it is entered. Setup and settings are in
[backend/README.md](../backend/README.md) and [app/README.md](../app/README.md).

## From news to a suggestion

```mermaid
sequenceDiagram
  participant App
  participant API as Backend
  participant Feeds as News feeds
  participant LLM as Claude Haiku 5.5
  loop every 30 minutes
    API->>Feeds: read feeds, merge, drop duplicates, tag coins
    opt articles changed and last take is 6 h old
      API->>LLM: articles as untrusted data
      LLM-->>API: JSON: summary, sentiment, good, bad, disagreements
      API->>API: check quotes and article numbers
    end
  end
  App->>API: GET /api/picks
  API->>API: PickEngine: take + wallet + money rules = euro amount
  API-->>App: amount, reason, rule, counterpoint, sources
```

## Choices and what they cost

| Choice | Why | The price |
|---|---|---|
| **The LLM judges, code decides amounts.** `PickEngine` is a pure function over the take, the wallet and the rules. | Limits can't be talked around by a model or a planted headline, and every rule has a test. | The engine only sees a sentiment and a confidence level, so it misses nuance. |
| **LLM output is checked on arrival.** A link survives only if its words are in the summary and the article exists; unknown sentiment becomes "mixed". | Readers can check a claim in one tap. | Some valid links get dropped. |
| **A cheap model, picked by a side-by-side test.** Three models got the same 60 real headlines ([tools/llm-test](../tools/llm-test)). | Haiku 5.5 was best at spotting where sources disagree, for an estimated €1–2 a month. | It was slower than Gemini Flash-Lite: 8–19 s against 1.5–4 s per coin. News is read in the background to hide that. |
| **Exchanges behind an interface** (`IExchangeConnector`). | Kraken and Coinbase came in as more connectors next to Bitvavo, and public wallet addresses did the same without a key. | Every exchange has its own names, signatures and staking rules to translate. |
| **One upstream price connection per exchange.** The backend subscribes only for coins an app is watching (Bitvavo, or Kraken for what Bitvavo doesn't sell) and fans out over SignalR. | Many open apps cost one connection, and nobody watching costs none. | The backend must handle reconnects and silent, dead connections itself. |
| **Prices reach the screen at most every 500 ms.** | A burst of ticks costs one rebuild. | Prices can be half a second old. |
| **Built-in Postgres** that the backend downloads and runs. | A real database with nothing to install. An own server is one setting away. | A slower first start and about 25 MB of download. |
| **An own small push plugin** instead of `firebase_messaging`. | The official one pulls a C++ SDK of about 960 MB into clean Windows builds. | Android only, and ours to maintain. |

## Security

- Exchange keys can only read: the app can't trade or withdraw. A key is checked once, then stored encrypted. A Kraken or
  Coinbase key that can do more than read is refused.
- A wallet needs only its public address. The app stops anything that looks like a private key or recovery phrase before
  it is sent, and addresses stay out of the logs. The free services that look up a balance do see the address.
- Every endpoint needs a login unless it is explicitly open. Without a password only the same machine gets in.
- Rate and size limits per client, a password on the built-in Postgres, an allowed host list against DNS rebinding, strict response headers, size caps on feeds.
- Articles are treated as untrusted input, both in the prompt and in the links the app opens.

## Quality

- Repositories and outside services sit behind interfaces, so tests run on fakes without a network. The database tests
  run against a real Postgres.
- Every widget in the Widgetbook is opened by a test, on the real theme.
- CI formats, analyzes, builds and tests app and backend on each pull request; warnings fail the backend build.
  A merge to `main` that changes the app publishes a release with the APK, web version and backend; backend changes
  follow at night.

## Known limits

- One user per backend: one password and one wallet.
- Google News RSS allows personal use only, so a public release needs another source.
- Reddit is out: it closed its feeds and its public API to new apps.
- Profit and loss is the value change of what you hold now, not your real buy price.
