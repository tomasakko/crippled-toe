import 'package:android_push/android_push.dart';

import '../../../core/api/backend_client.dart';
import '../domain/push_status.dart';
import 'web_push/web_push.dart';

const _pushPath = '/api/push';
const _devicesPath = '$_pushPath/devices';
const _noContent = 204;

/// Tells the backend where this device takes pushes, so fired alerts reach it.
Future<PushStatus> registerForPush(BackendClient backend, WebPush webPush) async {
  final permission = webPush.permission;
  if (permission == PushStatus.on) return _registerWebApp(backend, webPush);
  if (permission != PushStatus.unavailable) return permission;

  final token = await AndroidPush.start();
  if (token == null) return PushStatus.unavailable;
  final isRegistered = await _register(backend, {'token': token, 'platform': 'android'});
  return isRegistered ? PushStatus.on : PushStatus.unavailable;
}

Future<PushStatus> _registerWebApp(BackendClient backend, WebPush webPush) async {
  try {
    final status = await backend.getJson(_pushPath);
    final subscription = await webPush.subscribe(status['webPushKey'] as String);
    final isRegistered = await _register(backend, {
      'token': subscription.endpoint,
      'platform': 'web',
      'webKeys': {'p256dh': subscription.p256dh, 'auth': subscription.auth},
    });
    return isRegistered ? PushStatus.on : PushStatus.failed;
  } on Object {
    return PushStatus.failed;
  }
}

Future<bool> _register(BackendClient backend, Map<String, Object> device) async {
  final response = await backend.putJson(_devicesPath, device);
  return response.statusCode == _noContent;
}

/// Stops pushes to this device. Best effort and brief: signing out must work with the backend off.
Future<void> unregisterFromPush(BackendClient backend, WebPush webPush) async {
  try {
    final token = await webPush.unsubscribe() ?? await AndroidPush.start();
    if (token == null) return;
    await backend.delete(_devicesPath, body: {'token': token}).timeout(_unregisterTimeout);
  } on Object {
    return;
  }
}

const _unregisterTimeout = Duration(seconds: 5);
