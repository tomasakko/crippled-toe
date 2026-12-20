import 'package:flutter/foundation.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../../../core/api/backend_providers.dart';
import '../../../core/config/app_config.dart';

/// Whether the backend has a password, and whether this device is signed in to it.
@immutable
class AuthStatus {
  const AuthStatus({this.hasPassword = false, this.isSignedIn = false});

  final bool hasPassword;
  final bool isSignedIn;
}

final authStatusProvider = FutureProvider<AuthStatus>((ref) async {
  if (AppConfig.demoData) return const AuthStatus(isSignedIn: true);
  final json = await ref.watch(backendClientProvider).getJson('/api/auth/status');
  return AuthStatus(hasPassword: json['passwordSet'] as bool, isSignedIn: json['signedIn'] as bool);
});
