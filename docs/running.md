# Running and releasing

## Start it on your PC

Double-click **`start.bat`** in the repo folder (Windows). It switches to `main` and updates the code (skipped when you have
edited code files; new files such as built apps don't count), starts the backend in its own window, waits until it answers on
`http://localhost:5080`, then runs the desktop app. Closing the app stops the backend too. Needs Git, the .NET 10 SDK and
Flutter on your PATH.

**With your phone:** double-click **`start-phone.bat`** instead. It does the same, but the backend also listens on your
home network and keeps running after you close the desktop app (close the backend window to stop it), and it prints the server address for the app's Settings › Backend. Set a backend password first
(`Auth:Password`, see [backend/README.md](../backend/README.md)); without one the backend refuses other devices.

**Desktop shortcut:** the first run of either script adds a **Crippled Toe** shortcut with the app icon to your desktop.
It runs `start-phone.bat`, so one double-click updates everything and serves both this PC and your phone. When the
update brought new code, a backend that is still running restarts with it. Delete the shortcut and
it comes back on the next run; the phone app itself updates through Obtainium.

**Without your PC:** double-click **`deploy.bat`** to put the backend on your own small server or a Raspberry Pi at home,
or to update it there. See "Your own server" and "On a Raspberry Pi" in [backend/README.md](../backend/README.md). After that, `start.bat` only starts the app.

From a terminal, `start.bat -Demo` uses the demo wallet (sample coins at real prices) and `start.bat -NoPull` skips the
update. The script itself is `tools/start/start.ps1`.

## Releases

`.github/workflows/release.yml` builds a [GitHub Release](../../../releases) about 10 minutes after an app change lands
on `main`. Backend changes wait for the nightly build (around 3:00 Dutch winter time). Need one sooner? On GitHub:
Actions › Release › Run workflow. Each release holds:

| File | What |
|---|---|
| `crippled-toe.apk` | The Android app (64-bit phones). Install it on the phone (allow "install unknown apps" once). |
| `crippled-toe-web.zip` | The web version, with Widgetbook under `/widgetbook/`. |
| `crippled-toe-backend-win-x64.zip` / `-linux-x64.zip` / `-linux-arm64.zip` (Raspberry Pi) | The backend; needs the [.NET 10 runtime](https://dotnet.microsoft.com/download/dotnet/10.0). Run `CrippledToe.Api.exe --urls http://localhost:5080`. |

### Updates on your phone

[Obtainium](https://github.com/ImranR98/Obtainium) on the phone watches the releases and installs new versions.

1. On the PC you build the app on, double-click **`phone-updates.bat`** once. It copies that PC's signing key and the push
   config to the clipboard, one at a time, and opens the GitHub page to paste each into.
2. On GitHub: Actions › Release › Run workflow, and wait until it is done (about 10 minutes).
3. On the phone: install Obtainium's APK from its [releases](https://github.com/ImranR98/Obtainium/releases), tap
   **Add app**, enter `https://github.com/tomasakko/crippled-toe`, tap **Add**, then **Install** or **Update**.

An update keeps your sign-in and server address. Keep a backup of `%USERPROFILE%\.android\debug.keystore`: without that
key, a new version only installs after removing the old one. An APK you build yourself needs a `--build-number` above the
installed one (release `v0.1.20` has 2020).

### Optional secrets

Optional repository secrets turn on more, all free:

| Secret / variable | Effect |
|---|---|
| `GOOGLE_SERVICES_JSON` (contents of `google-services.json`) | Push notifications in the APK. |
| `ANDROID_KEYSTORE_BASE64` | A fixed signing key, so a new APK installs over the old one. Without it each build has another key and the old app must be removed first. `phone-updates.bat` sets it to your PC's debug key. For a key of your own, also set `ANDROID_KEYSTORE_PASSWORD`, `ANDROID_KEY_ALIAS` and `ANDROID_KEY_PASSWORD`. |
| `FIREBASE_SERVICE_ACCOUNT` + variable `FIREBASE_PROJECT_ID` | Deploys the web version and Widgetbook to Firebase Hosting (`https://<project>.web.app`, Spark plan). |
| Variable `API_BASE_URL` | The backend address the builds start with (default `http://localhost:5080`; changeable in the app). |
| Variable `RECOMMENDATIONS` = `false` | Builds the information-only APK and web version (no picks, money rules or euro amounts), as a public release needs under MiCA. See backend/README.md. |
