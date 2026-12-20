import 'package:flutter/foundation.dart';
import 'package:flutter/services.dart';

/// FCM push on Android; does nothing elsewhere.
abstract final class AndroidPush {
  static const _channel = MethodChannel('crippled_toe/android_push');

  /// Prepares notifications and returns this device's FCM token, or null when
  /// push can't work here (not Android, Firebase not set up, permission denied).
  static Future<String?> start() async {
    if (kIsWeb || defaultTargetPlatform != TargetPlatform.android) return null;
    try {
      return await _channel.invokeMethod<String>('start');
    } on PlatformException {
      return null;
    }
  }
}
