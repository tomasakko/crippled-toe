import '../../domain/push_status.dart';
import 'web_push.dart';

WebPush createWebPush() => const _NoWebPush();

class _NoWebPush implements WebPush {
  const _NoWebPush();

  @override
  PushStatus get permission => PushStatus.unavailable;

  @override
  Future<void> askPermission() async {}

  @override
  Future<WebPushSubscription> subscribe(String publicKey) =>
      throw UnsupportedError('Web push needs a browser.');

  @override
  Future<String?> unsubscribe() async => null;
}
