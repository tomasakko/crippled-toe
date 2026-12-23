# backend/

ASP.NET Core backend (.NET 10). Parts: Bitvavo, Kraken and Coinbase read-only integration behind an exchange interface (phase 3),
the news reader with an LLM take per coin refreshed in the background, live prices over SignalR, price alerts with
FCM push (phase 6) and picks (phase 8), all stored in a built-in Postgres.

| Project | What it is |
|---|---|
| `src/CrippledToe.Api` | The ASP.NET Core web API (minimal APIs). |
| `tests/CrippledToe.Api.Tests` | xUnit tests that host the API in memory (`WebApplicationFactory`). |
| `src/CrippledToe.News` | The free news reader (class library). |
| `src/CrippledToe.News.Cli` | A small command-line tool to try the reader. |
| `tests/CrippledToe.News.Tests` | xUnit tests with fixture feeds (no network). |
| `src/CrippledToe.Portfolio` | Exchange interface, the read-only Bitvavo, Kraken and Coinbase connectors and the portfolio service (class library). |
| `tests/CrippledToe.Portfolio.Tests` | xUnit tests against fake exchanges (no network). |
| `src/CrippledToe.Alerts` | Price alerts, the monitor that fires them on live prices, FCM push (class library). |
| `tests/CrippledToe.Alerts.Tests` | xUnit tests with fake prices and notifiers. |
| `src/CrippledToe.Picks` | Money rules, the picks engine (euro amounts inside the rules) and the pick log (class library). |
| `tests/CrippledToe.Picks.Tests` | xUnit tests for every rule in the engine and the log. |
| `src/CrippledToe.Core` | Storage: the built-in Postgres (or your own, or JSON files) and the shared `Ticker`. |
| `tests/CrippledToe.Database.Tests` | xUnit tests against a real Postgres (stored values, news archive). |

```sh
dotnet test                                                      # from backend/
dotnet run --project src/CrippledToe.Api                         # http://localhost:5080
dotnet format                                                    # CI runs --verify-no-changes
dotnet run --project src/CrippledToe.News.Cli -- BTC ETH KAS     # live headlines per coin
dotnet run --project src/CrippledToe.News.Cli -- BTC ETH KAS --out ../tools/llm-test/articles.json
```

The `--out` file has the shape `tools/llm-test/run_test.py` reads, so it refreshes the LLM test with today's news.

## API

| Route | What |
|---|---|
| `POST /api/auth/login` | Body `{ "password" }`. `200 { token, expiresAt }` (90 days), `401` wrong password, `409` no password set yet; 10 tries a minute (phase 7). |
| `GET /api/auth/status` | `{ passwordSet, signedIn }` for this request. |
| `GET /health` | Health check (`Healthy`). |
| `GET /api/info` | Name, version, environment and server time. |
| `GET /api/portfolio` | Holdings from every connected exchange, valued in euros, plus each exchange's state (phase 3). |
| `GET /api/prices/history?symbols=BTC,ETH&range=1W` | Price charts `{ range, coins: { BTC: [{ time, priceEur }] } }`, oldest first, for 1 to 25 coins over `1D`, `1W`, `1M` or `1Y`, from Bitvavo's public candles (15m, 1h, 4h, 1d; cached 1, 5, 15 and 30 minutes). Coins without a euro market are left out; `400` for a bad ticker or range. |
| `PUT /api/exchanges/{id}/credentials` | Body `{ "apiKey", "apiSecret" }`. Checks the key with the exchange, then stores it encrypted. `204`, or `400` (malformed), `404` (unknown exchange), `422` (refused, with the exchange's reason), `429`, `502`. |
| `DELETE /api/exchanges/{id}/credentials` | Forgets a key entered in the app (`204`). |
| `GET /api/news/{symbol}` | Recent articles about one coin (newest first) and the AI take on them: `take.state` is `ready`, `notConfigured` (no Anthropic key), `noNews` or `error` (phase 5). `400` for anything that isn't a ticker; 30 reads a minute per client. |
| `GET /api/alerts` | Every price alert, newest first: `{ id, symbol, direction (above/below), targetEur, enabled, createdAt, triggeredAt, triggeredPriceEur }` (phase 6). |
| `POST /api/alerts` | Body `{ "symbol", "direction", "targetEur" }`. `201` with the alert, or `400` with a reason (not a ticker, price ≤ 0, no euro market, already past the target, more than 100 alerts). |
| `PUT /api/alerts/{id}` | Body `{ "enabled" }`: switch off, or on (which re-arms an alert that fired; `400` with a reason while the price is still past the target). `404` when unknown. |
| `DELETE /api/alerts/{id}` | `204`, or `404`. |
| `GET /api/push` | `{ "configured" }`: whether FCM is set up. |
| `PUT` / `DELETE /api/push/devices` | Body `{ "token", "platform" }`: (un)register a phone's FCM token. |
| `GET /api/rules` | `{ rules, isSet, starter, riskTaker }`: your money rules (Starter until you save some) and both presets (phase 8). |
| `PUT /api/rules` | Body: the rules (`profile`, `budgetPeriod` month/week/none, `budgetEur`, `bigCoinSharePercent`, `maxPerCoinPercent`, `minBuyEur`, `steadyBuying`, `steadyBuyingFrequency`, `coolDown`, `coolDownJumpPercent`, `maxPerPickPercent`). `400` with a reason when out of range. |
| `GET /api/picks` | `{ madeAt, rules, rulesSet, suggestedTotalEur, picks, warnings }`. Each pick: `action` buy/hold, `suggestedEur`, `isHeld` (false = "Start with"), `isSteadyBuy`, `confidence`, `reason`, `ruleNote`, `counterpoint`, `sources`. Cached 15 minutes; the first call reads every coin's news (up to a minute or two). |
| `GET /api/picks/history` | `{ scores, recent }`: how the picks did after 7 and after 30 days, next to Bitcoin and Ethereum, and the latest 100 logged picks (first one per coin per day). |
| `GET /api/portfolio/history` | `{ days: [{ readAt, totalEur }] }`: what the wallet was worth on every saved day, oldest first. |
| `GET /api/portfolio/years/{year}` | `{ year, spentEur, receivedEur, feesEur, coins, trades, warnings }`: every coin bought and sold for euros in that year (this one and the five before it), fees included, with totals and the average buy price per coin. `warnings` says which trades are missing. |
| `GET /api/portfolio/years/{year}/export` | The same year as an Excel file, plus the wallet at the start and end of it (see "Year export"). |
| `GET /openapi/v1.json` | OpenAPI document (Development only). |
| SignalR `/hubs/prices` | Live prices (phase 4). Call `Watch(["BTC", "ETH"])` (at most 50 tickers); it returns the latest known prices, then `PriceChanged({ symbol, priceEur, change1DPercent, at })` arrives for every change. Every connection also gets `AlertTriggered(alert)` when a price alert fires. |

Errors come back as RFC 7807 problem details. CORS allows GET, POST (SignalR), PUT and DELETE from loopback origins (the
app's web build on this machine) and from the origins in `Cors:Origins` (the hosted web version).

## Login (phase 7)

Every endpoint needs a login except `/health`, `/api/info` and `/api/auth/*` (deny by default). The backend has one
password, its owner's:

```sh
cd src/CrippledToe.Api
dotnet user-secrets set "Auth:Password" "<a long password>"     # on a server: env var Auth__Password
```

The app signs in under **Settings › Backend** and keeps the token in the platform's secure store; it is sent as
`Authorization: Bearer <token>` (the price hub takes it as `access_token`). Tokens are Data Protection payloads that
expire after 90 days (`Auth:SessionLifetime`) and carry a fingerprint of the password, so **changing the password signs
every device out**.

**Setup mode:** without a password, only calls from this machine (loopback) get in, without login, so the desktop app
keeps working out of the box; other websites open in your browser are refused. Set a password before anything else can reach the backend. Behind a proxy on the same
machine the backend uses the client address the proxy passes on (`X-Forwarded-For`), for this and for rate limits.
Login attempts are limited to 10 a minute per client; all addresses of one IPv6 network (/64) count as one client.
Requests over 64 KB are refused.

### Using the backend from a phone or the web version

1. Set a password (above).
2. Run `start-phone.bat` in the repo folder. Or by hand: listen on the network and accept your PC's address, e.g. for
   `192.168.1.20`:
   `dotnet run --project src/CrippledToe.Api --urls http://0.0.0.0:5080 --AllowedHosts "localhost;192.168.1.20"`.
3. In the app: Settings › Backend › Server address `http://192.168.1.20:5080`, then sign in.
4. For the hosted web version also allow its origin: `--Cors:Origins:0 https://<project>.web.app`.

Plain http is fine on a home network; away from home the backend runs on its own server or Raspberry Pi with https:

## Your own server

`deploy.bat` in the repo folder puts the backend on a small Linux server (Debian 12/13 or Ubuntu 24.04, 2 GB memory is
plenty), so the app and alerts work without your PC. Run it again to update; the old version comes back by itself when
the new one doesn't start. Have a Raspberry Pi? See "On a Raspberry Pi" below instead.

**Once:**

1. Order a server with its own IPv4 address, e.g. netcup's
   [VPS nano](https://www.netcup.com/en/server/vps/vps-nano-g11.5s-iv-6m-nue). You get its IP address and root password by email.
2. Get a free name for it at [duckdns.org](https://www.duckdns.org): sign in, pick a name, put the server's IP address
   in **current ip** and press **update ip**. https needs a name.
3. Set a backend password of at least 12 characters on your PC (see Login above), if you haven't yet.
4. Double-click `deploy.bat` and give it the name (`<yours>.duckdns.org`) and, once, the root password.
5. In the app on every device: Settings › Backend › Server address `https://<yours>.duckdns.org`, then sign in.
6. Make a new **View access only** key at Bitvavo with the server's IP address in the IP whitelist, and enter it in the
   app. Then delete the old key.

**What it sets up** (`tools/server/install.sh`): the backend as a service that restarts by itself, under its own user
with few rights; [Caddy](https://caddyserver.com) in front with automatic https; a firewall that only lets SSH and web
traffic in; SSH by key only; automatic security updates (restarting at 04:30 when needed).

- **Settings** are your PC's user secrets (password, Anthropic key, Firebase), sent on every deploy to
  `/etc/crippled-toe`. Change them on the PC and deploy again.
- **Data** (alerts, money rules, news, the exchange key) is in `/var/lib/crippled-toe`, readable by the backend only.
  Linux has no DPAPI, so the key that decrypts the exchange key is in that folder too: that is why the Bitvavo key
  must be view-only and tied to the server's IP. Alerts and rules on your PC don't move along; set them again.
- **Backups:** the backend makes one a day (see Backups below), on the server's own disk. Copy them to your PC now and
  then, or turn on the provider's backups, so a broken server doesn't take them along:
  `scp -i ~/.ssh/crippled_toe "root@<yours>.duckdns.org:/var/lib/crippled-toe/data/backups/*" <a folder on your PC>`.
- `start.bat` only starts the app from then on, against the server (`-Demo` and `start-phone.bat` still use this PC).
  To go back to a backend on this PC, delete `%LOCALAPPDATA%\CrippledToe\server-address.txt`.
- Logs: `ssh -i ~/.ssh/crippled_toe root@<yours>.duckdns.org journalctl -u crippled-toe -n 100`.

## On a Raspberry Pi

A Raspberry Pi at home can do the same job as a rented server, for only the electricity. `deploy.bat` puts the
backend on it, and [Tailscale](https://tailscale.com) (free for personal use) lets your own phone and PC reach it from
anywhere. Nothing on your router changes, and nobody else can see the backend.

**What you need**

- A **Raspberry Pi 4 or 5** with 2 GB memory or more. A Pi 3 or Zero 2 W should also work, more slowly. A Pi 1, 2 or
  the first Zero does not: they can't run the 64-bit system the backend needs.
- Its power supply and a microSD card of 16 GB or more. A network cable to the router is steadier than Wi-Fi.

**1. Prepare the card** (on your PC)

1. Install [Raspberry Pi Imager](https://www.raspberrypi.com/software/), start it and choose your Pi model.
2. As system choose *Raspberry Pi OS (other)* › **Raspberry Pi OS Lite (64-bit)**, then your card. The card is wiped.
3. Fill in the settings it asks for: hostname **`crippled-toe`**, a user name and password (remember both), your Wi-Fi
   if you don't use a cable, and under remote access turn on **SSH** with password.
4. Write the card, put it in the Pi and plug in the power. The first start takes a few minutes.

**2. Set up Tailscale** (on your PC and phone)

1. Make a free account at [tailscale.com](https://tailscale.com) and install the app on your PC and on your phone.
2. Sign in with the same account on both and leave Tailscale on.

**3. Put the backend on it** (on your PC, on the same network as the Pi)

1. Set a backend password of at least 12 characters, if you haven't yet (see Login above).
2. Double-click `deploy.bat`. As address type `crippled-toe.local`, then the user name and password from step 1.3.
3. A Tailscale link appears: open it and sign in, so the Pi joins your devices. A second link asks to turn on https:
   allow it.
4. At the end it shows the web address, like `https://crippled-toe.<something>.ts.net`. In the app on every device:
   Settings › Backend › Server address, then sign in.
5. On Tailscale's [Machines page](https://login.tailscale.com/admin/machines), open the menu behind the Pi and choose
   **Disable key expiry**. Otherwise the Pi drops off after 180 days until you sign it in again.
6. Make a new **View access only** key at Bitvavo with the IP address `deploy.bat` shows in its whitelist, and enter it
   in the app. That is your home's address, and your provider can change it: if Bitvavo starts refusing the key, put
   the new address in the whitelist.

Updating is double-clicking `deploy.bat` again, from anywhere with Tailscale on. Everything under "What it sets up" and
the list below it holds for the Pi too, with Tailscale in the place of Caddy. For the log and backup commands use
`root@crippled-toe.local`.

**Good to know**

- **Tailscale must be on** on the phone to open the app's data, also at home. Alert notifications arrive without it.
- **Copy the backups** to your PC now and then (command above): memory cards wear out, and the backups are on the same card.
- **Without Tailscale on the phone:** `ssh -i ~/.ssh/crippled_toe root@crippled-toe.local tailscale funnel --bg 5080`
  opens the same address to the whole internet, so only your password protects it. Undo it with
  `tailscale serve --bg 5080` in the same way.
- **Name not found?** Look up the Pi's IP address in your router and type that instead of `crippled-toe.local`.
- **New card in the Pi?** Run `ssh-keygen -R crippled-toe.local` first, because the Pi then has a new identity.
- **Switching from a server to a Pi:** run `deploy.bat crippled-toe.local`, then turn the old server off, or both send alerts.

## On an iPad or iPhone

The backend serves the web version of the app on its own address, so an iPad needs no App Store and no Mac.
`deploy.bat` puts it there (it needs Flutter on your PC, like `start.bat`).

1. In Safari open the server's address, e.g. `https://<yours>.duckdns.org`. With a Raspberry Pi, first install the
   Tailscale app on the iPad and sign in with the same account.
2. Tap **Share › Add to Home Screen**, and leave **Open as Web App** on.
3. Open **Crippled Toe** from the Home Screen and sign in under Settings › Backend. The server address is already filled in.
4. Alerts › **Turn on notifications**, and allow them. Needs iPadOS or iOS 16.4 or newer.

Updates come with the next `deploy.bat`; open the app again to get them. A login in Safari doesn't carry over to the
Home Screen app: Apple keeps the two apart.

## Live prices (phase 4)

`CrippledToe.Portfolio/Live`: while any app watches a coin, `LivePriceService` (a hosted service) keeps one connection to
Bitvavo's public WebSocket (`wss://ws.bitvavo.com/v2/`, no key) and subscribes to `ticker24h` for exactly the watched
markets. Coins Bitvavo doesn't sell go to Kraken's public WebSocket (`wss://ws.kraken.com/v2`, `ticker`) instead. Unchanged prices are dropped; `PriceBroadcaster` pushes the rest to the SignalR group of that coin. The feed
reconnects on its own (1 s, doubling to 60 s), and also when nothing arrives for `IdleTimeout` (60 s), which catches a
connection that died without closing. Nobody watching means no connection.

| Setting | Default | What |
|---|---|---|
| `LivePrices:Source` | `Bitvavo` | `Simulated`: a random walk (max 0.3% a step) from the latest REST price, for demos and offline checks. |
| `LivePrices:IdleTimeout` | `00:01:00` | Reconnect when the WebSocket is silent this long. |
| `LivePrices:MaxSymbolsPerWatcher` | `50` | Most coins one app connection may watch. |

**Demo wallet** (`Exchanges:Demo:Enabled=true`): a made-up wallet (BTC, ETH with some staked, SOL, KAS, XRP and €42.50)
valued at real Bitvavo prices, so the portfolio and live prices can be tried while the real account is empty:

```bash
cd backend/src/CrippledToe.Api
dotnet run --Exchanges:Demo:Enabled=true                               # real live prices from Bitvavo
dotnet run --Exchanges:Demo:Enabled=true --LivePrices:Source=Simulated  # no WebSocket needed
```

**Security (`ApiSecurity.cs`):** the API answers only to the host names in `AllowedHosts` (`localhost`, `127.0.0.1`,
`[::1]`; Development adds `10.0.2.2` for the Android emulator), which blocks DNS-rebinding pages from reading balances.
Every client IP gets 300 requests a minute, key endpoints 10 a minute (then `429`). Responses carry `nosniff`,
`X-Frame-Options: DENY`, `Referrer-Policy: no-referrer` and a locked-down CSP; `/api` responses are `no-store`.
Outside Development the API redirects to HTTPS and sends HSTS. Every endpoint needs a login (see Login above).

## Portfolio and exchanges

`CrippledToe.Portfolio` (`AddPortfolio()`):

- **`IExchangeConnector`**: one per place the user keeps coins. Returns balances per asset (available, in order,
  staked), euro cash as `EUR`. `BitvavoConnector` reads `/balance` and `/stakingBalance` with a signed request
  (HMAC-SHA256), `KrakenConnector` reads `BalanceEx` and `Ledgers` (HMAC-SHA512). `WalletConnector` reads
  the public addresses on one network. `CoinbaseConnector` reads the key's
  portfolio and the transactions per account, with a signed token (JWT, ES256) per call.
- **`IPriceSource`**: euro price plus 1D / 1W / 1Y change per coin. `BitvavoPriceSource` uses public market data,
  no key: `/ticker/24h` (price and 24h change, cached 15 s), daily candles per coin (1W and 1Y, cached 30 min) and
  `/assets` (names, cached 12 h). About 25 + 1 per coin weight points of Bitvavo's 1,000 a minute.
  `ExchangePrices` asks `KrakenPriceSource` for the coins Bitvavo doesn't sell: two public candle calls per coin.
  Those coins show in the portfolio, charts and alerts, but get no picks.
- **`PortfolioService`**: merges balances per coin across connectors, values them, sorts by value (coins without a
  euro market last, with a warning) and reports each exchange as `notConfigured`, `connected` or `error` with a
  message the app can show. An empty account is `connected` with no holdings and a total of 0.

`GET /api/portfolio` example (empty Bitvavo account):

```json
{ "currency": "EUR", "updatedAt": "2026-12-19T00:30:00+00:00", "totalEur": 0, "cashEur": 0, "holdings": [],
  "exchanges": [{ "id": "bitvavo", "name": "Bitvavo", "state": "connected", "syncedAt": "2026-12-19T00:30:00+00:00", "message": null }],
  "warnings": [] }
```

### Wallet history

`WalletRecorder` saves the wallet once a day: total, cash, and amount, price and value per coin. It keeps the first
reading of each day in the backend's own time zone (checked every 10 minutes), so on a server that is the value just
after midnight, also on 1 January. A day is only saved when every connected exchange answered with prices, and never
with the demo wallet. Days the backend was off are missing. `GET /api/portfolio/history` gives the totals.

### Year export

The app shows buys and sells per year (the receipt button on the portfolio screen) and saves a year as an Excel file with
four sheets: a summary, totals per coin, every trade, and the wallet at both ends of the year. That is what the Dutch tax
office [asks for](https://www.belastingdienst.nl/wps/wcm/connect/nl/werk-en-inkomen/content/aangifte-doen-en-belasting-betalen-met-cryptos):
the value on 1 January and, for the actual return, the value on 31 December and all purchases and sales. It is an overview, not tax advice.

- The wallet values come from the wallet history, so the backend has to run on 1 January. A missing day is named in the file.
- Not in it: swaps between coins, staking rewards, deposits and withdrawals.
- Most that is read per year: 2,000 buys and 2,000 sales on Bitvavo, about 125 trades on Kraken (its rate limit), and on
  Coinbase the latest 1,000 transactions per coin. Beyond that the app and the file say that the oldest are missing.
- Not yet checked with real trades: whether Bitvavo's `receivedAmount` of a sale is before the fee (assumed here), and
  whether a simple Coinbase trade already counts its fee.

### Connecting Bitvavo (view-only key)

1. On bitvavo.com (website, not the app), turn on two-factor login, then **Settings › API › Add new API key**.
2. Name it "Crippled Toe" and tick **View access only**. Leave Trade and Withdraw off. The IP whitelist is optional
   while the backend runs on your own PC; with your own server, enter that server's IP address.
3. Confirm with your 2FA code and copy the key and the secret. The secret is shown only once.
4. Start the backend (`dotnet run --project src/CrippledToe.Api`), open the app and paste both into the
   **Connect Bitvavo** form on the portfolio screen.

The app sends the key once to `PUT /api/exchanges/bitvavo/credentials` and never keeps it. The backend checks it
with a signed `/balance` call first; a refused key is not stored and the form shows Bitvavo's reason. An accepted
key is encrypted with ASP.NET Core Data Protection (DPAPI on Windows, keys in your user profile) and saved to
`%LOCALAPPDATA%\CrippledToe\exchange-credentials.json` (`Exchanges:DataDirectory` to change the folder). On Windows
the file is useless on another machine or user account. When the portfolio shows a rejected key, the app offers a
form to enter a new one.

### Connecting Kraken (read-only key)

1. On pro.kraken.com, open the menu under the person icon, then **Settings › API › Create API key**.
2. Tick only **Query Funds** and **Query Ledger Entries** (the ledger shows what you bought this month, for the budget).
3. On your own server, also turn on **IP Address Restriction** with that server's IP address.
4. Choose **Generate key** and paste the API key and the private key into the app: **Settings › Exchanges › Kraken ›
   Connect**, or the form on the portfolio screen when nothing is connected yet.

The backend asks Kraken what the key may do (`GetApiKeyInfo`) and refuses a key that can trade, withdraw or do anything
else than read. It is stored like the Bitvavo key. Use the key for this backend only: Kraken refuses calls when two
programs count up on the same key.

- Kraken's own names become normal tickers (`XXBT` is BTC, `DOT28.S` is staked DOT); staked and reward balances count.
- Other currencies than euros (dollars, pounds) show without a value.

### Connecting Coinbase (view-only key)

1. On [portal.cdp.coinbase.com](https://portal.cdp.coinbase.com/api-keys/secret), sign in with your Coinbase account
   and open **API Keys › Secret API keys › Create API key**.
2. Under **API restrictions**, tick only **View**. On your own server, also put that server's IP address in the allowlist.
3. Under **Advanced settings**, choose **ECDSA** as the signature algorithm. Coinbase's account API doesn't take Ed25519.
4. Create the key and paste its name (`organizations/.../apiKeys/...`) and the whole private key into the app:
   **Settings › Exchanges › Coinbase › Connect**.

The backend asks Coinbase what the key may do (`key_permissions`) and refuses one that can trade or transfer. Line breaks
lost while pasting are no problem.

- A key belongs to one Coinbase portfolio, and only that one counts. Staked coins count.
- Buys for the budget: buys in the Coinbase app, and orders on a euro market with their fee. Only when euros are the
  currency of your Coinbase account. Swaps from one coin to another are not buys.
- Prices still come from Bitvavo and Kraken; a coin neither of them sells shows without a value.
- Built from Coinbase's documentation, and not yet tried with a real account.

### Your own wallets (public addresses)

Coins you hold yourself, like on a Ledger, count too: **Settings › Your own wallets › Add an address**. `/api/wallets`
lists, adds (`POST` with `address` and an optional `name`) and removes them, up to 20. The network follows from the
address:

| Network | Read from (free, no key) | Counted |
|---|---|---|
| Bitcoin | mempool.space, then blockstream.info | Confirmed coins plus payments waiting for a block |
| Ethereum | PublicNode, then dRPC (`eth_getBalance`) | ETH only: no tokens, no staked ETH |
| Kaspa | api.kaspa.org | KAS |

- An address can only be looked at. Never enter a private key or recovery phrase; the app refuses what looks like one.
- These services see the address and the backend's IP address. The backend keeps addresses out of its own log.
- Bitcoin and Kaspa notice a typing mistake. Ethereum doesn't: a wrong address there shows 0 ETH.
- Bitcoin wallets move change to new addresses, so add every address that holds coins. Whole-wallet keys (xpub) are
  not supported yet.
- Balances are read again after 2 minutes. Money moved from an exchange to your own wallet is not a buy.

### Bitvavo key in configuration

Without the app, a Bitvavo key in configuration still works, and a key entered in the app wins over it:

```sh
cd backend/src/CrippledToe.Api
dotnet user-secrets set "Exchanges:Bitvavo:ApiKey" "<your key>"
dotnet user-secrets set "Exchanges:Bitvavo:ApiSecret" "<your secret>"
```

On a server use environment variables instead: `Exchanges__Bitvavo__ApiKey`, `Exchanges__Bitvavo__ApiSecret`.

Without a key the API still runs and reports each exchange as `notConfigured`; the app then shows the connect form.
A rejected key shows as `error` with Bitvavo's own reason (wrong secret, missing View permission, IP not
whitelisted). The secret never appears in logs or messages.

The key endpoints need a login like every other one, and no endpoint gives a stored key back. Without a password
(setup mode) only this machine can reach them, so set one before using the backend from a phone or a server.

## Storage (Postgres)

The backend keeps its data in Postgres. **There is nothing to install:** on the first start it downloads a small
Postgres 17 (about 25 MB, from Maven Central, checked against its SHA-256) and runs it itself, with the data in
`%LOCALAPPDATA%\CrippledToe\postgres` (`Storage:DataDirectory`). That first start takes a minute; later ones about
a second. Postgres stops with the backend; if the backend was killed, Postgres keeps running and the next start uses it.

| `Database:Mode` | What it does |
|---|---|
| `Embedded` (default) | The built-in Postgres above. Listens on localhost only, on a free port, with its own random password (`postgres/password` in the data folder), so other programs on the machine stay out. |
| `External` | Your own Postgres at `Database:ConnectionString` (user secrets), e.g. a hosted one later. |
| `Files` | No database: JSON files in the data folder, news only in memory (the tests use this). |

What is stored:

- `stored_values`: alerts, push devices, money rules, the pick log, the wallet history and the wallet addresses, one JSON row each. On the first start with
  Postgres, the old `alerts.json`, `push-devices.json`, `rules.json` and `picks-log.json` are moved in (the files
  stay as a backup, and are no longer read).
- `news_articles` (every article seen, kept a year), `coin_news` (each coin's latest news and take, so a restart
  starts from them) and `coin_takes` (every take made, to check them against prices later).
- Exchange keys stay in their own encrypted file (see Bitvavo below), not in the database.

If the built-in Postgres can't start the very first time (e.g. a missing Visual C++ runtime on Windows), the backend
logs why and goes on with JSON files, so it still starts. Once Postgres has run, a failure stops the backend instead,
so data is never split. Tests: `tests/CrippledToe.Database.Tests` start their own throwaway Postgres (Postgres refuses
to run as root), or use the server in `CRIPPLED_TOE_TEST_POSTGRES` (a connection string).

### Backups

Once a day (two minutes after the start, or shortly after midnight) the backend writes `crippled-toe-<date>.zip` to
`backups` in the data folder and keeps the newest 30. It holds every stored value as a JSON file, so it restores on any
machine: Windows, a server or a Raspberry Pi. Not in it: news (read again by itself) and the exchange keys (make a new
one). With `Database:Mode=Files` there is no backup; copy the data folder instead.

| Setting | Default | What |
|---|---|---|
| `Backup:Folder` | `backups` in the data folder | Another disk, a USB stick or a synced folder such as OneDrive. It must exist: an unplugged drive is logged as an error, not backed up elsewhere. On the server the service may only write in `/var/lib/crippled-toe`; add `ReadWritePaths=` for another folder. |
| `Backup:Keep` | `30` | How many daily backups stay. |
| `Backup:Enabled` | `true` | |

**Restore:** stop the backend, unpack the zip into an empty data folder (`%LOCALAPPDATA%\CrippledToe`, or
`/var/lib/crippled-toe/data`, owned by `crippled-toe`), start the backend and enter the exchange key again. Files are
only read in when the database doesn't have that value yet, so an existing `postgres` folder must be moved away first.

## News and AI take per coin (phase 5)

`GET /api/news/{symbol}` (`ICoinNews`, registered with `AddCoinNews`) reads the coin's news with the news reader below,
then asks **Claude Haiku 5.5** (`claude-haiku-5-5`, low effort, official `Anthropic` C# SDK) for a take: a 2 to 3
sentence summary, the sentiment (positive / mixed / negative) and where sources disagree, with article numbers. The
reply is structured JSON, checked on arrival (unknown sentiment becomes mixed, unknown article numbers are dropped,
text is capped). The prompt treats articles as untrusted data, and counts regulation and tax news for the
Netherlands or the EU as relevant (`Takes:Country`).

- **Key:** `dotnet user-secrets set "Anthropic:ApiKey" "<key>"` in `src/CrippledToe.Api` (or `ANTHROPIC_API_KEY`).
  Without one the articles still come back, with `take.state = notConfigured`. The key never reaches the app.
- **Background refresh:** every 30 minutes (`NewsRefresh:Interval`, first run a minute after start) the backend reads
  the news of your coins and the well-known ones picks look at, one coin at a time, and saves it. Opening a coin or
  the picks then shows saved news at once. News older than 45 minutes (`Takes:NewsCacheDuration`) is read again on
  opening. `NewsRefresh:Enabled=false` turns the refresh off.
- **Cost:** a new take is asked only when the coin's articles changed **and** the last take is 6 hours old
  (`Takes:TakeRefreshAfter`); until then the last take stays, with its article numbers moved to the new list. That
  is at most 4 takes a day per coin, about €1–2 a month for 12 coins. A failed take is retried after a minute.
- **Demo:** `dotnet run --Takes:Source=Demo` writes a fake take from the headlines (it says so), to try the app without a key.
- **First read is slow:** without saved news it fetches every feed (about 15 s), then waits for the LLM.

## Price alerts and push (phase 6)

`AddPriceAlerts` (`CrippledToe.Alerts`): alerts are kept in the database (see Storage). `AlertMonitor` (a hosted service) keeps the live price feed subscribed to every
coin with an armed alert and checks them every 5 seconds (`Alerts:CheckInterval`). The first time a price crosses the
target, the alert fires once: it switches itself off, keeps when and at what price it fired, and goes out through every
`IAlertNotifier`: FCM push to registered phones, and `AlertTriggered` over the price hub to every open app (desktop has
no FCM). Switching it on again re-arms it. A new or re-armed alert whose price was already passed is refused, so it
can't fire by accident. A check that fails (e.g. the database is down) is logged and tried again on the next round.

### Push on an iPad, iPhone or in a browser (web push, free)

Works by itself on a backend with https, without Apple or Firebase accounts: see "On an iPad or iPhone" above. The
backend makes its own key pair on first use (`WebPushKeys`, private half encrypted) and sends each alert encrypted, so
only that browser can read it. It accepts push addresses of Apple, Google, Mozilla and Microsoft only.

### Push on Android (Firebase Cloud Messaging, free)

Push stays off until both sides are set up; alerts still show in the open app without it.

1. Create a project at [console.firebase.google.com](https://console.firebase.google.com) (Spark plan, free; no
   Analytics needed).
2. **Android app:** add an Android app with package name `nl.crippledtoe.crippled_toe`, download
   `google-services.json` and put it in `app/android/app/` (git-ignored). The next Android build picks it up.
3. **Backend:** Project settings › Service accounts › Generate new private key. Save the JSON **outside the repo**,
   e.g. `%LOCALAPPDATA%\CrippledToe\firebase-service-account.json`, then in `src/CrippledToe.Api`:
   ```sh
   dotnet user-secrets set "Push:Fcm:ProjectId" "<your-project-id>"
   dotnet user-secrets set "Push:Fcm:CredentialsFile" "<path to the JSON>"
   ```
   Use the full path (`C:\Users\...`): `%LOCALAPPDATA%` and `$env:LOCALAPPDATA` inside the setting are not expanded.
4. Open the app on the phone once: it asks for notification permission and registers its token
   (kept in the database). Tokens FCM rejects are dropped.

The backend sends through the FCM HTTP v1 API with that service account (scope `firebase.messaging` only).

## Picks and money rules (phase 8)

`GET /api/picks` looks at the coins you hold plus the well-known ones (`KnownCoins`), reads their news take
(phase 5) and turns it into a euro amount that always stays inside your rules (`PickEngine`):

- **Positive news:** up to *max per suggestion* % of your budget, scaled by confidence (high 100%, medium 60%,
  low 30%). Confidence comes from the number of articles and drops a level when sources disagree.
- **Negative news:** hold, never add. **Mixed news:** at most the smallest buy, with the take's good and bad
  points side by side (`GoodNews`/`BadNews`, each linked to its article) so you decide. **No take:** hold. Coins you don't hold (`KnownCoins`: Bitcoin,
  Ethereum, Solana, Cardano, XRP, Kaspa, Dogecoin, Chainlink, Hedera, Litecoin, Sui) always show under "Start
  with": a buy when the news says so and the rules leave room, otherwise at €0 ("Not now") with why (mixed or
  negative news, or the rule that held it back). Those €0 ideas aren't logged. Without an Anthropic key there are no takes, so picks warn that new-coin ideas need one.
- **Steady buying:** Bitcoin and Ethereum get the smallest buy every week or month, whatever the news. It counts
  what you bought in its own period: with a monthly budget and weekly buys that is the month (4 buys at once),
  otherwise the week or month you picked, also with a weekly budget or none.
- **What you already bought counts:** euros spent on buys since the period started (1st of the month or Monday,
  the backend's local time; from the same trade history as the year export, fees included) come off the budget,
  the big/small split and steady buying. A source whose history can't be read gives a warning.
- **Limits, in order:** cool-down after a day's jump, max in one coin (of the money in coins plus what is left of
  this period's budget), the big/small coin split of the budget, then the smallest buy (a small signal rounds up to it when
  every limit leaves room, otherwise it is dropped). When the max per suggestion is below the smallest buy, only
  steady buying suggests anything. The total never passes the budget.
- Each pick shows why (the take), which rule set the amount, a counterpoint (a disagreement, a recent rise or a
  thin signal) and up to 3 sources.
- The result also has what was spent this period, the budget left and the euro cash, with a warning when the
  picks add up to more than the cash. Picks are cached 15 minutes, but a new coin, a buy, a deposit or
  an exchange that stops or starts answering resets them.
- Every pick is logged (first per coin per day) and judged twice, after 7 and after 30 days, from Bitvavo's daily
  prices (`PickJudge`): a buy was right when the price rose, a hold when it didn't. A result is saved once and never
  changes. The buys' average (weighted by euros, without fees) stands next to the same euros put half in Bitcoin and half in Ethereum
  at the same moment, because in a rising market almost every buy looks right.

Rules and the log live in the database (see Storage). Not financial advice.

### Information-only mode (public release)

Under MiCA, concrete buy amounts count as licensed investment advice, so a public release runs without them. Set
`Recommendations:Enabled=false` (appsettings, user secrets, or the env var `Recommendations__Enabled=false`): the
picks and rules endpoints are not mapped (404), nothing is logged, and `/api/info` reports `"recommendations": false`,
so the app hides the Picks tab, the money rules and the suggested amount. News, takes, prices and alerts stay. The
app can also be built information-only, whatever backend it talks to: `--dart-define=RECOMMENDATIONS=false`.

## News reader

Free, no API keys (the plan decided 17 Dec 2026). Per read it:

1. Fetches every **publisher RSS feed** (Cointelegraph, Decrypt, The Block, CryptoSlate, Cryptonews, U.Today,
   Bitcoin Magazine), the **YouTube channel feeds** (Coin Bureau, Benjamin Cowen, Bankless, The Defiant,
   Altcoin Daily: video titles and descriptions, free, no key) and one **Google News RSS search per coin**, all at once.
   A downloaded feed is reused for 5 minutes (`News:FeedCacheDuration`), so reading several coins in a row
   downloads each publisher feed once. Google searches run one at a time,
   because Google answers bursts with HTTP 429. 429 and 503 are retried twice.
2. Drops non-news (exchange converter and "live price" pages) and anything older than 3 days.
3. Tags each article with the coins it names: full names and aliases in any case ("bitcoin's", "Ether"),
   tickers only in capitals ("BTC", "$SOL"), so "Canada" is not Cardano and "Tether" is not Ether.
   A Google result only counts for a coin when its headline names the coin.
4. Merges the same story from several feeds (same link without tracking parameters, or near-identical
   headline). The publisher's copy wins, because it has a summary; Google gives headlines only.
5. Returns the newest 20 per coin, plus an ok/failed status per feed. A failing feed never stops the rest.

Use it from the API (registered in `Program.cs`):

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
    "YouTube": { "Enabled": true, "Channels": [ { "Name": "Coin Bureau", "ChannelId": "UCqK_GSMbpiV8spgD3ZGloSw" } ] },
    "HackerNews": { "Enabled": true, "MinPoints": 5, "MaxResults": 20 },
    "BlockedTitlePatterns": [ "^Convert \\d", "\\blive exchange rate\\b" ]
  }
}
```

Reddit is not a source: it stopped its RSS feeds on 13 Nov 2026, stopped taking new public API apps on
31 Oct 2026 and ends the public Data API in March 2027. For community talk the reader follows two **Lemmy**
communities instead (lemmy.world `c/cryptocurrency` and `c/bitcoin`): Lemmy is an open, Reddit-like forum with free
RSS per community. They are quiet (a few posts a week), so most reads get nothing from them; add busier communities to
`News:Feeds` when you find them. Checked 20 Dec 2026: Bluesky's public search answers 403 to servers, hnrss was down,
and Mastodon hashtag feeds were mostly spam, so none of those are used.

Busier community talk comes from the official coin forums (Discourse, free `latest.rss`): Delving Bitcoin (BTC),
Ethereum Research (ETH), the Solana forum (SOL) and the Cardano forum (ADA). Their topics rarely name the coin, so a
feed with `"Coin": "ADA"` counts every item for that coin, and `"MaxItems": 5` keeps only its newest topics so a busy
forum can't push the news out of the 20 per coin. **Hacker News** comes in through its free, official Algolia search
API, one search per coin; only stories with at least `MinPoints` votes whose headline names the coin count, and the
link goes to the HN discussion. Not used (checked 20 Dec 2026): Stocktwits (very busy, but its terms forbid automated
reading without written permission), Bitcointalk (RSS switched off), X (paid API) and Telegram (needs scraping or a
bot in each channel). Reddit's paid Data API has no self-serve plan: you apply through its request form and get a
custom quote (reported around $0.24 per 1,000 calls, which would be under €1 a month for us).

More sources (such as the NewsData.io free plan) plug in by implementing `INewsSource`
and registering it; the reader merges every registered source.

### Notes from the first live run (18 Dec 2026)

- All 7 publisher feeds and Google News answered; about 20 articles each for BTC, ETH, SOL, ADA and XRP.
- CoinDesk's feed answers 429 to server requests, so it is off by default; CoinDesk stories still arrive via Google News.
- Bitcoin Magazine's old `/.rss/full/` URL redirects to plain http; the reader uses `https://bitcoinmagazine.com/feed`.
- Small coins get little news: Kaspa had 1 real article in 2 days. Publisher feeds rarely cover it, so Google News does the work.
- Google News RSS is not an official API, and its terms allow personal, non-commercial feed readers only.
  Fine for the MVP; recheck before any public release.
- Articles are stored in Postgres and refreshed every 30 minutes (see Storage and News above).
