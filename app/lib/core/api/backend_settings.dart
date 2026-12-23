import 'package:flutter/foundation.dart';
import 'package:flutter_secure_storage/flutter_secure_storage.dart';
import 'package:shared_preferences/shared_preferences.dart';

import '../config/app_config.dart';

/// Where the backend runs and this device's login to it.
@immutable
class BackendSettings {
  const BackendSettings({required this.baseUrl, this.token});

  /// The build's default: `API_BASE_URL`, no login.
  factory BackendSettings.defaults() =>
      BackendSettings(baseUrl: Uri.base.resolve(AppConfig.apiBaseUrl));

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
    final url = await _readOrNull(
      () async => (await SharedPreferences.getInstance()).getString(_urlKey),
    );
    final token = await _readOrNull(() => _secure.read(key: _tokenKey));
    return BackendSettings(
      baseUrl: (url == null ? null : Uri.tryParse(url)) ?? BackendSettings.defaults().baseUrl,
      token: token,
    );
  }

  /// A broken store (e.g. no keyring on Linux) must not stop the app, or cost it the other setting.
  static Future<String?> _readOrNull(Future<String?> Function() read) async {
    try {
      return await read();
    } on Object {
      return null;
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
