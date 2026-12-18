import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';

import '../../features/alerts/presentation/alerts_screen.dart';
import '../../features/picks/presentation/picks_screen.dart';
import '../../features/portfolio/presentation/portfolio_screen.dart';
import '../../features/settings/presentation/settings_screen.dart';
import '../layout/app_shell.dart';

abstract final class AppRoutes {
  static const portfolio = '/portfolio';
  static const picks = '/picks';
  static const alerts = '/alerts';
  static const settings = '/settings';
}

final routerProvider = Provider<GoRouter>((ref) {
  final router = GoRouter(
    initialLocation: AppRoutes.portfolio,
    routes: [
      StatefulShellRoute.indexedStack(
        builder: (context, state, shell) => AppShell(navigationShell: shell),
        branches: [
          for (final (path, screen) in [
            (AppRoutes.portfolio, const PortfolioScreen()),
            (AppRoutes.picks, const PicksScreen()),
            (AppRoutes.alerts, const AlertsScreen()),
            (AppRoutes.settings, const SettingsScreen()),
          ])
            StatefulShellBranch(
              routes: [GoRoute(path: path, builder: (context, state) => screen)],
            ),
        ],
      ),
    ],
  );
  ref.onDispose(router.dispose);
  return router;
});
