# Running and releasing

## Start it on your PC

Double-click **`start.bat`** in the repo folder (Windows). It updates the code from `main` (skipped when you have local
changes or are on another branch), starts the backend in its own window, waits until it answers on
`http://localhost:5080`, then runs the desktop app. Closing the app stops the backend too. Needs Git, the .NET 10 SDK and
Flutter on your PATH.

**With your phone:** double-click **`start-phone.bat`** instead. It does the same, but the backend also listens on your
home network, and it prints the server address for the app's Settings › Backend. Set a backend password first
(`Auth:Password`, see [backend/README.md](../backend/README.md)); without one the backend refuses other devices.

**Without your PC:** double-click **`deploy.bat`** to put the backend on your own small server or a Raspberry Pi at home,
or to update it there. See "Your own server" and "On a Raspberry Pi" in [backend/README.md](../backend/README.md). After that, `start.bat` only starts the app.

From a terminal, `start.bat -Demo` uses the demo wallet (sample coins at real prices) and `start.bat -NoPull` skips the
update. The script itself is `tools/start/start.ps1`.

## Releases

Once a night (around 3:00 Dutch winter time), `.github/workflows/release.yml` builds a
[GitHub Release](../../../releases) when the app or backend changed that day. Need one sooner? On GitHub: Actions ›
Release › Run workflow. Each release holds:

| File | What |
|---|---|
| `crippled-toe.apk` | The Android app. Install it on the phone (allow "install unknown apps" once). |
| `crippled-toe-web.zip` | The web version, with Widgetbook under `/widgetbook/`. |
| `crippled-toe-backend-win-x64.zip` / `-linux-x64.zip` / `-linux-arm64.zip` (Raspberry Pi) | The backend; needs the [.NET 10 runtime](https://dotnet.microsoft.com/download/dotnet/10.0). Run `CrippledToe.Api.exe --urls http://localhost:5080`. |

Optional repository secrets turn on more, all free:

| Secret / variable | Effect |
|---|---|
| `GOOGLE_SERVICES_JSON` (contents of `google-services.json`) | Push notifications in the APK. |
| `ANDROID_KEYSTORE_BASE64`, `ANDROID_KEYSTORE_PASSWORD`, `ANDROID_KEY_ALIAS`, `ANDROID_KEY_PASSWORD` | A fixed signing key, so a new APK installs over the old one. Without them each build is signed with that runner's debug key and the old app must be uninstalled first. Make one with `keytool -genkey -v -keystore release.jks -keyalg RSA -keysize 2048 -validity 10000 -alias crippled-toe`, then `base64 -w0 release.jks`. |
| `FIREBASE_SERVICE_ACCOUNT` + variable `FIREBASE_PROJECT_ID` | Deploys the web version and Widgetbook to Firebase Hosting (`https://<project>.web.app`, Spark plan). |
| Variable `API_BASE_URL` | The backend address the builds start with (default `http://localhost:5080`; changeable in the app). |
| Variable `RECOMMENDATIONS` = `false` | Builds the information-only APK and web version (no picks, money rules or euro amounts), as a public release needs under MiCA. See backend/README.md. |
