# Crippled Toe

*(Say it fast: "crypto".)*

A personal crypto helper: follow your Bitvavo wallet, read the news per coin summarised by an LLM,
get euro-level suggestions that stay inside your own money rules, and set price alerts.
Personal use and portfolio project.

## Status

Phases 1 to 6 are done (design, foundation, portfolio, live prices, news, price alerts); phase 7 adds releases and a
login. See [CLAUDE.md](CLAUDE.md) for the full plan of action, decisions and current status.

## Start it on your PC

Double-click **`start.bat`** in the repo folder (Windows). It updates the code from `main` (skipped when you have local
changes or are on another branch), starts the backend in its own window, waits until it answers on
`http://localhost:5080`, then runs the desktop app. Closing the app stops the backend too. Needs Git, the .NET 10 SDK and
Flutter on your PATH.

**With your phone:** double-click **`start-phone.bat`** instead. It does the same, but the backend also listens on your
home network, and it prints the server address for the app's Settings › Backend. Set a backend password first
(`Auth:Password`, see [backend/README.md](backend/README.md)); without one the backend refuses other devices.

**Without your PC:** double-click **`deploy.bat`** to put the backend on your own small server, or to update it there. See
"Your own server" in [backend/README.md](backend/README.md). After that, `start.bat` only starts the app.

From a terminal, `start.bat -Demo` uses the demo wallet (sample coins at real prices) and `start.bat -NoPull` skips the
update. The script itself is `tools/start/start.ps1`.

## Releases

Every change on `main` builds a [GitHub Release](../../releases) (`.github/workflows/release.yml`) with:

| File | What |
|---|---|
| `crippled-toe.apk` | The Android app. Install it on the phone (allow "install unknown apps" once). |
| `crippled-toe-web.zip` | The web version, with Widgetbook under `/widgetbook/`. |
| `crippled-toe-backend-win-x64.zip` / `-linux-x64.zip` | The backend; needs the [.NET 10 runtime](https://dotnet.microsoft.com/download/dotnet/10.0). Run `CrippledToe.Api.exe --urls http://localhost:5080`. |

Optional repository secrets turn on more, all free:

| Secret / variable | Effect |
|---|---|
| `GOOGLE_SERVICES_JSON` (contents of `google-services.json`) | Push notifications in the APK. |
| `ANDROID_KEYSTORE_BASE64`, `ANDROID_KEYSTORE_PASSWORD`, `ANDROID_KEY_ALIAS`, `ANDROID_KEY_PASSWORD` | A fixed signing key, so a new APK installs over the old one. Without them each build is signed with that runner's debug key and the old app must be uninstalled first. Make one with `keytool -genkey -v -keystore release.jks -keyalg RSA -keysize 2048 -validity 10000 -alias crippled-toe`, then `base64 -w0 release.jks`. |
| `FIREBASE_SERVICE_ACCOUNT` + variable `FIREBASE_PROJECT_ID` | Deploys the web version and Widgetbook to Firebase Hosting (`https://<project>.web.app`, Spark plan). |
| Variable `API_BASE_URL` | The backend address the builds start with (default `http://localhost:5080`; changeable in the app). |
| Variable `RECOMMENDATIONS` = `false` | Builds the information-only APK and web version (no picks, money rules or euro amounts), as a public release needs under MiCA. See backend/README.md. |

## Layout

| Folder | What |
|---|---|
| `app/` | Flutter app: Riverpod, go_router, feature-first, cyber theme from the app suite |
| `backend/` | ASP.NET Core API + the free RSS news reader |
| `.github/workflows/` | CI (format, analyze, test, APK build) and the release workflow |
| `tools/start/` | The script behind `start.bat` |
| `tools/llm-test/` | Side-by-side test of shortlisted LLMs on real headlines (needs your own API keys, run locally) |

Design tokens and shared components live in the app suite, [`tomasakko/app-suite`](https://github.com/tomasakko/app-suite),
shared with Dragon These Dungeons and future apps.

## Stack

Flutter · Riverpod · Widgetbook · ASP.NET Core · SignalR · Postgres · Firebase Cloud Messaging · GitHub Actions

## Disclaimer

Not financial advice. Suggestions are generated from your own rules and public news, and can be wrong.
