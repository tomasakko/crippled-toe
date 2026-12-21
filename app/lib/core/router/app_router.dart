import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';
import 'package:suite_ui/suite_ui.dart';

import '../../features/alerts/presentation/alerts_screen.dart';
import '../../features/picks/presentation/picks_providers.dart';
import '../../features/picks/presentation/picks_screen.dart';
import '../../features/picks/presentation/rules_setup_screen.dart';
import '../../features/portfolio/presentation/portfolio_screen.dart';
import '../../features/settings/presentation/settings_screen.dart';
import '../layout/app_shell.dart';

abstract final class AppRoutes {
  static const portfolio = '/portfolio';
  static const picks = '/picks';
  static const alerts = '/alerts';
  static const settings = '/settings';
  static const setup = '/setup';

  /// Shown only while recommendations are on.
  static const recommendations = [picks, setup];
}

final routerProvider = Provider<GoRouter>((ref) {
  final router = GoRouter(
    initialLocation: AppRoutes.portfolio,
    // Read, not watched: rebuilding the router would lose the open tab.
    redirect: (context, state) =>
        !ref.read(recommendationsEnabledProvider) &&
            AppRoutes.recommendations.contains(state.matchedLocation)
        ? AppRoutes.portfolio
        : null,
    routes: [
      // Outside the shell, so it brings its own background.
      GoRoute(
        path: AppRoutes.setup,
        builder: (context, state) => const SuiteBackground(child: RulesSetupScreen()),
      ),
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
  ref.listen(recommendationsEnabledProvider, (_, _) => router.refresh());
  ref.onDispose(router.dispose);
  return router;
});
