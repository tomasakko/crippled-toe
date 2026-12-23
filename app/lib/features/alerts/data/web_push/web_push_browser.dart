import 'dart:convert';
import 'dart:js_interop';
import 'dart:js_interop_unsafe';
import 'dart:typed_data';

import 'package:web/web.dart' as web;

import '../../domain/push_status.dart';
import 'web_push.dart';

WebPush createWebPush() => const _BrowserPush();

class _BrowserPush implements WebPush {
  const _BrowserPush();

  static const _workerPath = 'push-worker.js';

  @override
  PushStatus get permission {
    final hasPush =
        globalContext.has('Notification') &&
        globalContext.has('PushManager') &&
        web.window.navigator.has('serviceWorker');
    if (!hasPush) {
      return _isAppleTouchDevice && !_isOnHomeScreen
          ? PushStatus.needsHomeScreen
          : PushStatus.unavailable;
    }
    return switch (web.Notification.permission) {
      'granted' => PushStatus.on,
      'denied' => PushStatus.blocked,
      _ => PushStatus.needsPermission,
    };
  }

  @override
  Future<void> askPermission() => web.Notification.requestPermission().toDart;

  @override
  Future<WebPushSubscription> subscribe(String publicKey) async {
    final container = web.window.navigator.serviceWorker;
    await container.register(_workerPath.toJS).toDart;
    final pushManager = (await container.ready.toDart).pushManager;
    final key = base64Url.decode(base64Url.normalize(publicKey));

    var subscription = await pushManager.getSubscription().toDart;
    if (subscription != null && !_isMadeWith(key, subscription)) {
      // The backend has new keys, e.g. after a restored backup.
      await subscription.unsubscribe().toDart;
      subscription = null;
    }
    subscription ??= await pushManager
        .subscribe(
          web.PushSubscriptionOptionsInit(userVisibleOnly: true, applicationServerKey: key.toJS),
        )
        .toDart;
    return (
      endpoint: subscription.endpoint,
      p256dh: _encodedKey(subscription, 'p256dh'),
      auth: _encodedKey(subscription, 'auth'),
    );
  }

  @override
  Future<String?> unsubscribe() async {
    if (permission != PushStatus.on) return null;
    final registration = await web.window.navigator.serviceWorker.getRegistration().toDart;
    final subscription = await registration?.pushManager.getSubscription().toDart;
    if (subscription == null) return null;
    await subscription.unsubscribe().toDart;
    return subscription.endpoint;
  }

  static bool _isMadeWith(Uint8List key, web.PushSubscription subscription) {
    final used = subscription.options.applicationServerKey?.toDart.asUint8List();
    return used != null && base64Url.encode(used) == base64Url.encode(key);
  }

  static String _encodedKey(web.PushSubscription subscription, String name) =>
      base64Url.encode(subscription.getKey(name)!.toDart.asUint8List()).replaceAll('=', '');

  /// An iPad calls itself a Mac, but no Mac has a touch screen.
  static bool get _isAppleTouchDevice {
    final navigator = web.window.navigator;
    return RegExp('iPhone|iPad').hasMatch(navigator.userAgent) ||
        (navigator.userAgent.contains('Macintosh') && navigator.maxTouchPoints > 1);
  }

  static bool get _isOnHomeScreen => web.window.matchMedia('(display-mode: standalone)').matches;
}
