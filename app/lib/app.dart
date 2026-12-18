import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:material_ui/material_ui.dart';

import 'core/router/app_router.dart';
import 'core/theme/app_theme.dart';

class CrippledToeApp extends ConsumerWidget {
  const CrippledToeApp({super.key});

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    return MaterialApp.router(
      title: 'Crippled Toe',
      debugShowCheckedModeBanner: false,
      theme: AppTheme.cyber(),
      routerConfig: ref.watch(routerProvider),
    );
  }
}
