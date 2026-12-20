import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:material_ui/material_ui.dart';

import 'app.dart';
import 'core/api/backend_providers.dart';
import 'core/api/backend_settings.dart';

Future<void> main() async {
  WidgetsFlutterBinding.ensureInitialized();
  final backend = await BackendSettingsStore().load();
  runApp(
    ProviderScope(
      overrides: [initialBackendSettingsProvider.overrideWithValue(backend)],
      child: const CrippledToeApp(),
    ),
  );
}
