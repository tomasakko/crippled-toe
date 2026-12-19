import 'package:material_ui/material_ui.dart';

import '../../../core/widgets/placeholder_screen.dart';

class SettingsScreen extends StatelessWidget {
  const SettingsScreen({super.key});

  @override
  Widget build(BuildContext context) => const PlaceholderScreen(
    title: 'Settings',
    comingIn: 'Your money rules and exchanges come with the setup flow.',
  );
}
