import 'package:android_push/android_push.dart';

import '../../../core/api/backend_client.dart';

const _devicesPath = '/api/push/devices';

/// Hands this phone's FCM token to the backend so fired alerts reach it.
/// Does nothing off Android or when Firebase isn't set up.
Future<bool> registerForPush(BackendClient backend) async {
  final token = await AndroidPush.start();
  if (token == null) return false;
  final response = await backend.putJson(_devicesPath, {'token': token, 'platform': 'android'});
  return response.statusCode == 204;
}

/// Stops pushes to this phone. Best effort and brief: signing out must work with the backend off.
Future<void> unregisterFromPush(BackendClient backend) async {
  try {
    final token = await AndroidPush.start();
    if (token == null) return;
    await backend.delete(_devicesPath, body: {'token': token}).timeout(_unregisterTimeout);
  } on Object {
    return;
  }
}

const _unregisterTimeout = Duration(seconds: 5);
