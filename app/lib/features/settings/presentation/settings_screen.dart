import 'package:material_ui/material_ui.dart';
import 'package:suite_ui/suite_ui.dart';

import 'widgets/backend_panel.dart';

/// Settings: the backend connection and sign-in. Money rules join in phase 8.
class SettingsScreen extends StatelessWidget {
  const SettingsScreen({super.key});

  @override
  Widget build(BuildContext context) => Scaffold(
    appBar: AppBar(title: const Text('SETTINGS')),
    body: ListView(
      padding: const EdgeInsets.all(Tokens.space55),
      children: [
        Center(
          child: ConstrainedBox(
            constraints: const BoxConstraints(maxWidth: Tokens.sizePanelMax),
            child: const BackendPanel(),
          ),
        ),
      ],
    ),
  );
}
