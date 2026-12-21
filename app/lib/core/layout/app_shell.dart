import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';
import 'package:suite_ui/suite_ui.dart';

import '../../features/picks/presentation/picks_providers.dart';

/// The four top-level tabs, in nav order; the position is the router's shell branch.
const appDestinations = [
  (label: 'Portfolio', icon: Icons.donut_large_outlined, selected: Icons.donut_large),
  (label: 'Picks', icon: Icons.auto_awesome_outlined, selected: Icons.auto_awesome),
  (label: 'Alerts', icon: Icons.notifications_none, selected: Icons.notifications),
  (label: 'Settings', icon: Icons.tune_outlined, selected: Icons.tune),
];

/// Picks' position in [appDestinations], hidden when recommendations are off.
const _picksBranch = 1;

/// Wraps every tab: cyber background plus adaptive navigation. Picks is left
/// out when recommendations are off.
class AppShell extends ConsumerWidget {
  const AppShell({super.key, required this.navigationShell});

  final StatefulNavigationShell navigationShell;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final isDesktop = MediaQuery.sizeOf(context).width >= Tokens.breakpointDesktop;
    final showPicks = ref.watch(recommendationsEnabledProvider);
    final destinations = [
      for (final (branch, destination) in appDestinations.indexed)
        if (showPicks || branch != _picksBranch) (branch: branch, destination: destination),
    ];
    final index = destinations
        .indexWhere((d) => d.branch == navigationShell.currentIndex)
        .clamp(0, destinations.length - 1);

    void openTab(int i) {
      final branch = destinations[i].branch;
      navigationShell.goBranch(branch, initialLocation: branch == navigationShell.currentIndex);
    }

    if (isDesktop) {
      return SuiteBackground(
        child: Row(
          children: [
            NavigationRail(
              key: const Key('side-nav'),
              extended: true,
              minExtendedWidth: Tokens.sizeNavWidth,
              selectedIndex: index,
              onDestinationSelected: openTab,
              destinations: [
                for (final (:destination, branch: _) in destinations)
                  NavigationRailDestination(
                    icon: Icon(destination.icon),
                    selectedIcon: Icon(destination.selected),
                    label: Text(destination.label),
                  ),
              ],
            ),
            Expanded(child: navigationShell),
          ],
        ),
      );
    }

    return SuiteBackground(
      child: Scaffold(
        body: navigationShell,
        bottomNavigationBar: NavigationBar(
          key: const Key('bottom-nav'),
          selectedIndex: index,
          onDestinationSelected: openTab,
          destinations: [
            for (final (:destination, branch: _) in destinations)
              NavigationDestination(
                icon: Icon(destination.icon),
                selectedIcon: Icon(destination.selected),
                label: destination.label,
              ),
          ],
        ),
      ),
    );
  }
}
