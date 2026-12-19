import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../config/app_config.dart';
import 'backend_client.dart';

/// One HTTP client for every feature that calls the backend.
final backendClientProvider = Provider<BackendClient>((ref) {
  final backend = BackendClient(baseUrl: Uri.parse(AppConfig.apiBaseUrl));
  ref.onDispose(backend.close);
  return backend;
});
