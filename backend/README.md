# backend/

ASP.NET Core backend (.NET 10). Planned parts: Bitvavo read-only integration (behind an exchange interface),
news ingestion, LLM summaries (behind a model interface), SignalR for live prices, Postgres, and FCM for price alerts.

The web API project itself comes with phase 2. What is here now:

| Project | What it is |
|---|---|
| `src/CrippledToe.News` | The free news reader (class library). |
| `src/CrippledToe.News.Cli` | A small command-line tool to try the reader. |
| `tests/CrippledToe.News.Tests` | xUnit tests with fixture feeds (no network). |

```sh
dotnet test                                                      # from backend/
dotnet run --project src/CrippledToe.News.Cli -- BTC ETH KAS     # live headlines per coin
dotnet run --project src/CrippledToe.News.Cli -- BTC ETH KAS --out ../tools/llm-test/articles.json
```

The `--out` file has the shape `tools/llm-test/run_test.py` reads, so it refreshes the LLM test with today's news.

## News reader

Free, no API keys (the plan decided 17 Dec 2026). Per read it:

1. Fetches every **publisher RSS feed** (Cointelegraph, Decrypt, The Block, CryptoSlate, Cryptonews, U.Today,
   Bitcoin Magazine) and one **Google News RSS search per coin**, all at once. Google searches run one at a time,
   because Google answers bursts with HTTP 429. 429 and 503 are retried twice.
2. Drops non-news (exchange converter and "live price" pages) and anything older than 3 days.
3. Tags each article with the coins it names: full names and aliases in any case ("bitcoin's", "Ether"),
   tickers only in capitals ("BTC", "$SOL"), so "Canada" is not Cardano and "Tether" is not Ether.
   A Google result only counts for a coin when its headline names the coin.
4. Merges the same story from several feeds (same link without tracking parameters, or near-identical
   headline). The publisher's copy wins, because it has a summary; Google gives headlines only.
5. Returns the newest 20 per coin, plus an ok/failed status per feed. A failing feed never stops the rest.

Use it from the API (phase 2):

```csharp
builder.Services.AddNewsReader(builder.Configuration);   // binds the "News" section, all optional
// ...
var result = await newsReader.ReadAsync([KnownCoins.Find("BTC"), KnownCoins.Find("KAS")], ct);
foreach (var article in result.ByCoin["BTC"]) { /* Title, Url, Source, PublishedAt, Summary, Coins */ }
```

Settings (`appsettings.json`, every key optional; lists replace the defaults):

```json
{
  "News": {
    "MaxAge": "3.00:00:00",
    "MaxArticlesPerCoin": 20,
    "GoogleNews": { "Enabled": true, "Days": 2, "Language": "en-US", "Country": "US" },
    "Feeds": [ { "Name": "Decrypt", "Url": "https://decrypt.co/feed" } ],
    "BlockedTitlePatterns": [ "^Convert \\d", "\\blive exchange rate\\b" ]
  }
}
```

More sources (NewsData.io free plan, later Reddit and YouTube) plug in by implementing `INewsSource`
and registering it; the reader merges every registered source.

### Notes from the first live run (18 Dec 2026)

- All 7 publisher feeds and Google News answered; about 20 articles each for BTC, ETH, SOL, ADA and XRP.
- CoinDesk's feed answers 429 to server requests, so it is off by default; CoinDesk stories still arrive via Google News.
- Bitcoin Magazine's old `/.rss/full/` URL redirects to plain http; the reader uses `https://bitcoinmagazine.com/feed`.
- Small coins get little news: Kaspa had 1 real article in 2 days. Publisher feeds rarely cover it, so Google News does the work.
- Google News RSS is not an official API, and its terms allow personal, non-commercial feed readers only.
  Fine for the MVP; recheck before any public release.
- Not done yet: storing articles in Postgres and refreshing on a schedule. Those belong with the API in phase 2/5.
