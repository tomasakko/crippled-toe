import 'dart:convert';
import 'dart:io';

import 'package:crippled_toe/core/api/backend_client.dart';
import 'package:crippled_toe/core/api/backend_providers.dart';
import 'package:crippled_toe/core/api/backend_settings.dart';
import 'package:crippled_toe/features/settings/presentation/settings_screen.dart';
import 'package:flutter/services.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_secure_storage/flutter_secure_storage.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';
import 'package:material_ui/material_ui.dart';
import 'package:shared_preferences/shared_preferences.dart';
import 'package:suite_ui/suite_ui.dart';

/// Keeps saved settings in memory.
class MemorySettingsStore extends BackendSettingsStore {
  BackendSettings? saved;

  @override
  Future<void> save(BackendSettings settings) async => saved = settings;
}

/// A backend with password "hunter2": logs in, reports status by the Bearer header.
/// [seen] collects every call as "METHOD path". With [host] it only answers on that address.
MockClient fakeBackend(List<String> seen, {String? host}) => MockClient((request) async {
  if (host != null && request.url.host != host) throw const SocketException('refused');
  seen.add('${request.method} ${request.url.path}');
  final signedIn = request.headers['Authorization'] == 'Bearer session-1';
  return switch (request.url.path) {
    '/api/auth/login' when (jsonDecode(request.body) as Map)['password'] == 'hunter2' =>
      http.Response(jsonEncode({'token': 'session-1', 'expiresAt': '2027-03-20T00:00:00Z'}), 200),
    '/api/auth/login' => http.Response(jsonEncode({'detail': 'That password is not right.'}), 401),
    '/api/auth/status' => http.Response(
      jsonEncode({'passwordSet': true, 'signedIn': signedIn}),
      200,
    ),
    _ => http.Response('', signedIn ? 200 : 401),
  };
});

/// Fails on every call, like Linux without a keyring.
class _BrokenSecureStorage extends Fake implements FlutterSecureStorage {}

void main() {
  test('the client sends the token and turns 401 into "sign in"', () async {
    late http.BaseRequest seen;
    final client = BackendClient(
      baseUrl: Uri.parse('http://localhost:5080'),
      token: 'abc',
      client: MockClient((request) async {
        seen = request;
        return http.Response('', 401);
      }),
    );

    await expectLater(
      client.getJson('/api/portfolio'),
      throwsA(isA<BackendLoginRequiredException>()),
    );
    expect(seen.headers['Authorization'], 'Bearer abc');
  });

  test('any failure to connect reads as "can\'t reach the backend"', () async {
    final client = BackendClient(
      baseUrl: Uri.parse('https://localhost:5080'),
      client: MockClient((_) async => throw const HandshakeException('bad certificate')),
    );

    await expectLater(
      client.getJson('/api/portfolio'),
      throwsA(
        isA<BackendUnavailableException>().having(
          (e) => e.message,
          'message',
          contains("Can't reach"),
        ),
      ),
    );
  });

  test('saving the same address keeps the login; another address signs out', () async {
    final signedIn = BackendSettings(baseUrl: Uri.parse('http://pc:5080'), token: 'session-1');
    final container = ProviderContainer(
      overrides: [
        backendSettingsStoreProvider.overrideWithValue(MemorySettingsStore()),
        initialBackendSettingsProvider.overrideWithValue(signedIn),
      ],
    );
    addTearDown(container.dispose);
    final settings = container.read(backendSettingsProvider.notifier);

    await settings.setBaseUrl(Uri.parse('http://pc:5080'));
    expect(container.read(backendSettingsProvider).token, 'session-1');
    await settings.setBaseUrl(Uri.parse('http://other:5080'));
    expect(container.read(backendSettingsProvider).token, isNull);
  });

  test('a broken secure store costs the login, not the server address', () async {
    SharedPreferences.setMockInitialValues({'backend.url': 'http://192.168.1.20:5080'});

    final loaded = await BackendSettingsStore(secure: _BrokenSecureStorage()).load();

    expect(loaded.baseUrl, Uri.parse('http://192.168.1.20:5080'));
    expect(loaded.token, isNull);
  });

  testWidgets('signing in with the right password keeps the token; a wrong one says so', (
    tester,
  ) async {
    tester.view.physicalSize = const Size(800, 1600);
    tester.view.devicePixelRatio = 1;
    addTearDown(tester.view.reset);
    // This phone's push token, as the Android plugin gives it.
    tester.binding.defaultBinaryMessenger.setMockMethodCallHandler(
      const MethodChannel('crippled_toe/android_push'),
      (_) async => 'fcm-token',
    );
    final seen = <String>[];
    final store = MemorySettingsStore();
    final container = ProviderContainer(
      overrides: [
        backendSettingsStoreProvider.overrideWithValue(store),
        httpClientProvider.overrideWithValue(fakeBackend(seen)),
      ],
    );
    addTearDown(container.dispose);
    await tester.pumpWidget(
      UncontrolledProviderScope(
        container: container,
        child: MaterialApp(theme: SuiteTheme.cyber(), home: const SettingsScreen()),
      ),
    );
    await tester.pumpAndSettle();
    expect(find.text('Not signed in.'), findsOneWidget);

    await tester.enterText(find.byKey(const Key('backend-password')), 'wrong');
    await tester.tap(find.byKey(const Key('sign-in')));
    await tester.pumpAndSettle();
    expect(find.text('That password is not right.'), findsOneWidget);

    await tester.enterText(find.byKey(const Key('backend-password')), 'hunter2');
    await tester.tap(find.byKey(const Key('sign-in')));
    await tester.pumpAndSettle();
    expect(find.text('Signed in.'), findsOneWidget);
    expect(store.saved?.token, 'session-1');

    await tester.tap(find.byKey(const Key('sign-out')));
    await tester.pumpAndSettle();
    expect(store.saved?.token, isNull);
    expect(seen, contains('DELETE /api/push/devices')); // no more pushes to a signed-out phone
    expect(find.text('Not signed in.'), findsOneWidget);
  });

  testWidgets('a phone that has no server address yet can fill it in and sign in at once', (
    tester,
  ) async {
    tester.view.physicalSize = const Size(800, 1600);
    tester.view.devicePixelRatio = 1;
    addTearDown(tester.view.reset);
    final store = MemorySettingsStore();
    await tester.pumpWidget(
      ProviderScope(
        overrides: [
          backendSettingsStoreProvider.overrideWithValue(store),
          httpClientProvider.overrideWithValue(fakeBackend([], host: 'pc')),
        ],
        child: MaterialApp(theme: SuiteTheme.cyber(), home: const SettingsScreen()),
      ),
    );
    await tester.pumpAndSettle();
    expect(find.textContaining("Can't reach"), findsWidgets);

    await tester.enterText(find.byKey(const Key('backend-url')), 'http://pc:5080');
    await tester.enterText(find.byKey(const Key('backend-password')), 'hunter2');
    await tester.tap(find.byKey(const Key('sign-in')));
    await tester.pumpAndSettle();

    expect(find.text('Signed in.'), findsOneWidget);
    expect(store.saved?.baseUrl, Uri.parse('http://pc:5080'));
    expect(store.saved?.token, 'session-1');
  });
}
