import 'dart:convert';

import 'package:crippled_toe/core/api/backend_client.dart';
import 'package:crippled_toe/core/api/backend_providers.dart';
import 'package:crippled_toe/features/alerts/data/push_registration.dart';
import 'package:crippled_toe/features/alerts/data/web_push/web_push.dart';
import 'package:crippled_toe/features/alerts/domain/push_status.dart';
import 'package:crippled_toe/features/alerts/presentation/alerts_providers.dart';
import 'package:crippled_toe/features/alerts/presentation/widgets/push_notice.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';
import 'package:material_ui/material_ui.dart';
import 'package:suite_ui/suite_ui.dart';

/// A browser whose user says [answer] when asked.
class FakeWebPush implements WebPush {
  FakeWebPush(this.permission, {this.answer = PushStatus.on});

  @override
  PushStatus permission;
  final PushStatus answer;
  String? subscribedWith;

  @override
  Future<void> askPermission() async => permission = answer;

  @override
  Future<WebPushSubscription> subscribe(String publicKey) async {
    subscribedWith = publicKey;
    return (endpoint: _endpoint, p256dh: 'browser-key', auth: 'browser-secret');
  }

  @override
  Future<String?> unsubscribe() async => subscribedWith == null ? null : _endpoint;
}

const _endpoint = 'https://web.push.apple.com/abc';

void main() {
  late List<String> calls;
  late http.Client server;
  late bool isBackendUp;
  BackendClient backend() => BackendClient(baseUrl: Uri.parse('http://backend'), client: server);

  setUp(() {
    calls = [];
    isBackendUp = true;
    server = MockClient((request) async {
      if (!isBackendUp) throw http.ClientException('No route');
      calls.add('${request.method} ${request.url.path} ${request.body}'.trim());
      return request.method == 'GET'
          ? http.Response('{"configured":false,"webPushKey":"server-key"}', 200)
          : http.Response('', 204);
    });
  });

  Future<void> pumpNotice(WidgetTester tester, WebPush webPush) async {
    await tester.pumpWidget(
      ProviderScope(
        overrides: [
          httpClientProvider.overrideWithValue(server),
          webPushProvider.overrideWithValue(webPush),
        ],
        child: MaterialApp(
          theme: SuiteTheme.cyber(),
          home: const Scaffold(body: PushNotice()),
        ),
      ),
    );
    await tester.pumpAndSettle();
  }

  test("a web app subscribes with the backend's key and hands over its address", () async {
    final webPush = FakeWebPush(PushStatus.on);

    expect(await registerForPush(backend(), webPush), PushStatus.on);

    expect(webPush.subscribedWith, 'server-key');
    expect(calls.first, 'GET /api/push');
    expect(calls.last, startsWith('PUT /api/push/devices'));
    expect(jsonDecode(calls.last.split(' ').last), {
      'token': _endpoint,
      'platform': 'web',
      'webKeys': {'p256dh': 'browser-key', 'auth': 'browser-secret'},
    });
  });

  test('nothing is registered before the user allowed it', () async {
    final webPush = FakeWebPush(PushStatus.needsPermission);

    expect(await registerForPush(backend(), webPush), PushStatus.needsPermission);

    expect(calls, isEmpty);
  });

  test('signing out ends the subscription here and on the backend', () async {
    final webPush = FakeWebPush(PushStatus.on);
    await registerForPush(backend(), webPush);

    await unregisterFromPush(backend(), webPush);

    expect(calls.last, 'DELETE /api/push/devices {"token":"$_endpoint"}');
  });

  testWidgets('one tap turns notifications on and the notice goes away', (tester) async {
    await pumpNotice(tester, FakeWebPush(PushStatus.needsPermission));

    await tester.tap(find.byKey(const Key('turn-on-push')));
    await tester.pumpAndSettle();

    expect(calls, hasLength(2));
    expect(find.byType(SuiteNotice), findsNothing);
  });

  testWidgets('a no is respected and says how to change it', (tester) async {
    await pumpNotice(tester, FakeWebPush(PushStatus.needsPermission, answer: PushStatus.blocked));

    await tester.tap(find.byKey(const Key('turn-on-push')));
    await tester.pumpAndSettle();

    expect(calls, isEmpty);
    expect(find.byKey(const Key('turn-on-push')), findsNothing);
    expect(find.textContaining('Notifications are blocked'), findsOneWidget);
  });

  testWidgets('a backend that is away gives another try', (tester) async {
    isBackendUp = false;
    await pumpNotice(tester, FakeWebPush(PushStatus.on));
    expect(find.textContaining("couldn't be turned on"), findsOneWidget);

    isBackendUp = true;
    await tester.tap(find.byKey(const Key('turn-on-push')));
    await tester.pumpAndSettle();

    expect(find.byType(SuiteNotice), findsNothing);
  });

  testWidgets('in Safari it explains the Home Screen', (tester) async {
    await pumpNotice(tester, FakeWebPush(PushStatus.needsHomeScreen));

    expect(find.textContaining('Add to Home Screen'), findsOneWidget);
  });
}
