import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../theme/tokens/tokens.dart';
import '../widgets/cyber_background.dart';

/// The four top-level tabs, in nav order.
const appDestinations = [
  (label: 'Portfolio', icon: Icons.donut_large_outlined, selected: Icons.donut_large),
  (label: 'Picks', icon: Icons.auto_awesome_outlined, selected: Icons.auto_awesome),
  (label: 'Alerts', icon: Icons.notifications_none, selected: Icons.notifications),
  (label: 'Settings', icon: Icons.tune_outlined, selected: Icons.tune),
];

/// Width from which the app uses the desktop layout (side nav instead of
/// the bottom nav), matching the 1440×900 desktop designs.
const desktopBreakpoint = 840.0;

/// Wraps every tab: cyber background plus adaptive navigation.
class AppShell extends StatelessWidget {
  const AppShell({super.key, required this.navigationShell});

  final StatefulNavigationShell navigationShell;

  void _go(int index) =>
      navigationShell.goBranch(index, initialLocation: index == navigationShell.currentIndex);

  @override
  Widget build(BuildContext context) {
    final wide = MediaQuery.sizeOf(context).width >= desktopBreakpoint;
    final index = navigationShell.currentIndex;

    if (wide) {
      return CyberBackground(
        child: Row(
          children: [
            NavigationRail(
              key: const Key('side-nav'),
              extended: true,
              minExtendedWidth: Tokens.sizeNavWidth,
              selectedIndex: index,
              onDestinationSelected: _go,
              destinations: [
                for (final d in appDestinations)
                  NavigationRailDestination(
                    icon: Icon(d.icon),
                    selectedIcon: Icon(d.selected),
                    label: Text(d.label),
                  ),
              ],
            ),
            Expanded(child: navigationShell),
          ],
        ),
      );
    }

    return CyberBackground(
      child: Scaffold(
        body: navigationShell,
        bottomNavigationBar: NavigationBar(
          key: const Key('bottom-nav'),
          selectedIndex: index,
          onDestinationSelected: _go,
          destinations: [
            for (final d in appDestinations)
              NavigationDestination(
                icon: Icon(d.icon),
                selectedIcon: Icon(d.selected),
                label: d.label,
              ),
          ],
        ),
      ),
    );
  }
}
