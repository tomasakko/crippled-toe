import 'package:android_push/android_push.dart';

import '../../../core/api/backend_client.dart';

/// Hands this phone's FCM token to the backend so fired alerts reach it.
/// Does nothing off Android or when Firebase isn't set up.
Future<bool> registerForPush(BackendClient backend) async {
  final token = await AndroidPush.start();
  if (token == null) return false;
  final response = await backend.putJson('/api/push/devices', {
    'token': token,
    'platform': 'android',
  });
  return response.statusCode == 204;
}
