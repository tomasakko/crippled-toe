import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';
import 'package:suite_ui/suite_ui.dart';

/// The four top-level tabs, in nav order.
const appDestinations = [
  (label: 'Portfolio', icon: Icons.donut_large_outlined, selected: Icons.donut_large),
  (label: 'Picks', icon: Icons.auto_awesome_outlined, selected: Icons.auto_awesome),
  (label: 'Alerts', icon: Icons.notifications_none, selected: Icons.notifications),
  (label: 'Settings', icon: Icons.tune_outlined, selected: Icons.tune),
];

/// Wraps every tab: cyber background plus adaptive navigation.
class AppShell extends StatelessWidget {
  const AppShell({super.key, required this.navigationShell});

  final StatefulNavigationShell navigationShell;

  void _openTab(int index) =>
      navigationShell.goBranch(index, initialLocation: index == navigationShell.currentIndex);

  @override
  Widget build(BuildContext context) {
    final isDesktop = MediaQuery.sizeOf(context).width >= Tokens.breakpointDesktop;
    final index = navigationShell.currentIndex;

    if (isDesktop) {
      return SuiteBackground(
        child: Row(
          children: [
            NavigationRail(
              key: const Key('side-nav'),
              extended: true,
              minExtendedWidth: Tokens.sizeNavWidth,
              selectedIndex: index,
              onDestinationSelected: _openTab,
              destinations: [
                for (final destination in appDestinations)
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
          onDestinationSelected: _openTab,
          destinations: [
            for (final destination in appDestinations)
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
