import 'package:flutter/foundation.dart';
import 'package:flutter_secure_storage/flutter_secure_storage.dart';
import 'package:shared_preferences/shared_preferences.dart';

import '../config/app_config.dart';

/// Where the backend runs and this device's login to it.
@immutable
class BackendSettings {
  const BackendSettings({required this.baseUrl, this.token});

  /// The build's default: `API_BASE_URL`, no login.
  factory BackendSettings.defaults() => BackendSettings(baseUrl: Uri.parse(AppConfig.apiBaseUrl));

  final Uri baseUrl;

  /// Session token from `POST /api/auth/login`; null when not signed in.
  final String? token;

  bool get isSignedIn => token != null;

  BackendSettings copyWith({Uri? baseUrl, String? token, bool clearToken = false}) =>
      BackendSettings(
        baseUrl: baseUrl ?? this.baseUrl,
        token: clearToken ? null : token ?? this.token,
      );
}

/// Keeps the server address in plain preferences and the session token in the
/// platform's secure store (Keystore, Keychain, Credential Manager).
class BackendSettingsStore {
  BackendSettingsStore({FlutterSecureStorage? secure})
    : _secure = secure ?? const FlutterSecureStorage();

  final FlutterSecureStorage _secure;

  static const _urlKey = 'backend.url';
  static const _tokenKey = 'backend.session';

  Future<BackendSettings> load() async {
    final defaults = BackendSettings.defaults();
    try {
      final url = (await SharedPreferences.getInstance()).getString(_urlKey);
      return BackendSettings(
        baseUrl: url == null ? defaults.baseUrl : Uri.parse(url),
        token: await _secure.read(key: _tokenKey),
      );
    } on Object {
      // A broken store (e.g. no keyring on Linux) must not stop the app; it starts signed out.
      return defaults;
    }
  }

  Future<void> save(BackendSettings settings) async {
    await (await SharedPreferences.getInstance()).setString(_urlKey, settings.baseUrl.toString());
    final token = settings.token;
    if (token == null) {
      await _secure.delete(key: _tokenKey);
    } else {
      await _secure.write(key: _tokenKey, value: token);
    }
  }
}
