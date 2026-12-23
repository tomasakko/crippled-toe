import 'dart:convert';

import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:http/http.dart' as http;

import 'backend_client.dart';
import 'backend_settings.dart';

/// What [BackendSettingsStore] loaded before the app started; `main` overrides it.
final initialBackendSettingsProvider = Provider<BackendSettings>(
  (ref) => BackendSettings.defaults(),
);

/// Saves settings; tests swap it for one that keeps nothing.
final backendSettingsStoreProvider = Provider<BackendSettingsStore>(
  (ref) => BackendSettingsStore(),
);

/// Server address and login; every backend call follows it.
final backendSettingsProvider = NotifierProvider<BackendSettingsNotifier, BackendSettings>(
  BackendSettingsNotifier.new,
);

class BackendSettingsNotifier extends Notifier<BackendSettings> {
  @override
  BackendSettings build() => ref.watch(initialBackendSettingsProvider);

  /// Points the app at another backend; its login doesn't carry over.
  Future<void> setBaseUrl(Uri baseUrl) async {
    if (baseUrl == state.baseUrl) return;
    await _update(BackendSettings(baseUrl: baseUrl));
  }

  /// Throws [LoginException] with a readable reason when the backend says no.
  Future<void> signIn(String password) async {
    // Not backendClientProvider: that one depends on these settings.
    final backend = BackendClient(baseUrl: state.baseUrl, client: ref.read(httpClientProvider));
    try {
      final response = await backend.postJson('/api/auth/login', {'password': password});
      if (response.statusCode != 200) {
        throw LoginException(
          BackendClient.problemDetail(response) ?? 'Sign-in failed (HTTP ${response.statusCode}).',
        );
      }
      final json = jsonDecode(utf8.decode(response.bodyBytes)) as Map<String, dynamic>;
      await _update(state.copyWith(token: json['token'] as String));
    } on BackendLoginRequiredException {
      throw const LoginException('That password is not right.');
    }
  }

  Future<void> signOut() => _update(state.copyWith(clearToken: true));

  Future<void> _update(BackendSettings settings) async {
    state = settings;
    await ref.read(backendSettingsStoreProvider).save(settings);
  }
}

class LoginException implements Exception {
  const LoginException(this.message);

  final String message;

  @override
  String toString() => message;
}

/// The connection pool under every backend call; tests swap in a fake backend.
final httpClientProvider = Provider<http.Client>((ref) {
  final client = http.Client();
  ref.onDispose(client.close);
  return client;
});

/// The backend client every feature uses, rebuilt when the address or login changes.
final backendClientProvider = Provider<BackendClient>((ref) {
  final settings = ref.watch(backendSettingsProvider);
  return BackendClient(
    baseUrl: settings.baseUrl,
    token: settings.token,
    client: ref.watch(httpClientProvider),
  );
});
