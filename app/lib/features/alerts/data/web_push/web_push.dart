import '../../domain/push_status.dart';
import 'web_push_unsupported.dart' if (dart.library.js_interop) 'web_push_browser.dart' as platform;

/// Where a browser takes pushes for this app, and the keys to encrypt them with.
typedef WebPushSubscription = ({String endpoint, String p256dh, String auth});

/// The browser's push notifications.
abstract interface class WebPush {
  /// This browser's push, or one that is always unavailable outside a browser.
  factory WebPush() => platform.createWebPush();

  /// [PushStatus.on] means permission is given; subscribing is still to do.
  PushStatus get permission;

  /// Shows the browser's question. Call it straight from a tap, before anything async.
  Future<void> askPermission();

  /// Subscribes this browser to pushes signed with [publicKey].
  Future<WebPushSubscription> subscribe(String publicKey);

  /// Ends the subscription and returns its endpoint; null when there was none.
  Future<String?> unsubscribe();
}
