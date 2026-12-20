import 'dart:convert';

import 'package:crippled_toe/core/api/backend_client.dart';
import 'package:crippled_toe/core/api/backend_providers.dart';
import 'package:crippled_toe/core/api/backend_settings.dart';
import 'package:crippled_toe/features/settings/presentation/settings_screen.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';
import 'package:material_ui/material_ui.dart';
import 'package:suite_ui/suite_ui.dart';

/// Keeps saved settings in memory.
class MemorySettingsStore extends BackendSettingsStore {
  BackendSettings? saved;

  @override
  Future<void> save(BackendSettings settings) async => saved = settings;
}

/// A backend with password "hunter2": logs in, reports status by the Bearer header.
MockClient fakeBackend() => MockClient((request) async {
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

  testWidgets('signing in with the right password keeps the token; a wrong one says so', (
    tester,
  ) async {
    tester.view.physicalSize = const Size(800, 1600);
    tester.view.devicePixelRatio = 1;
    addTearDown(tester.view.reset);
    final store = MemorySettingsStore();
    final container = ProviderContainer(
      overrides: [
        backendSettingsStoreProvider.overrideWithValue(store),
        httpClientProvider.overrideWithValue(fakeBackend()),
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
    expect(find.text('Not signed in.'), findsOneWidget);
  });
}
