/// Build-time settings, passed with `--dart-define`.
abstract final class AppConfig {
  /// Where the Crippled Toe backend runs. Default: the API on this machine
  /// (`dotnet run` in backend/src/CrippledToe.Api). On the Android emulator use
  /// `--dart-define=API_BASE_URL=http://10.0.2.2:5080`. The web version that the
  /// backend serves itself is built with `/`: the address it was opened on.
  static const apiBaseUrl = String.fromEnvironment(
    'API_BASE_URL',
    defaultValue: 'http://localhost:5080',
  );

  /// `--dart-define=DEMO_DATA=true` shows fixed sample holdings instead of
  /// calling the backend, e.g. for screenshots.
  static const demoData = bool.fromEnvironment('DEMO_DATA');

  /// `--dart-define=RECOMMENDATIONS=false` builds the information-only app:
  /// no Picks tab, money rules or euro amounts, whatever the backend says.
  /// Needed for a public release, where buy amounts count as advice under MiCA.
  static const recommendations = bool.fromEnvironment('RECOMMENDATIONS', defaultValue: true);
}
