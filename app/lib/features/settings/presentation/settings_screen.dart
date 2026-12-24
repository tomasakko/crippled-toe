import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:material_ui/material_ui.dart';
import 'package:suite_ui/suite_ui.dart';

import '../../../core/config/app_config.dart';
import '../../picks/presentation/picks_providers.dart';
import '../../picks/presentation/widgets/rules_summary.dart';
import 'widgets/backend_panel.dart';
import 'widgets/demo_panel.dart';
import 'widgets/exchanges_panel.dart';
import 'widgets/help_panel.dart';
import 'widgets/wallets_panel.dart';

/// Settings: the money rules, the connected exchanges, your own wallets, the backend
/// connection and sign-in, and the guides.
class SettingsScreen extends ConsumerWidget {
  const SettingsScreen({super.key});

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final rules = ref.watch(recommendationsEnabledProvider) ? ref.watch(rulesProvider).value : null;
    return Scaffold(
      appBar: AppBar(title: const Text('SETTINGS')),
      body: ListView(
        padding: const EdgeInsets.all(Tokens.space55),
        children: [
          Center(
            child: ConstrainedBox(
              constraints: const BoxConstraints(maxWidth: Tokens.sizePanelMax),
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.stretch,
                children: [
                  if (rules != null) ...[
                    MoneyRulesPanel(rules: rules.rules, isSet: rules.isSet),
                    const SizedBox(height: Tokens.space5),
                  ],
                  if (AppConfig.demoData)
                    const DemoPanel()
                  else ...[
                    const ExchangesPanel(),
                    const WalletsPanel(),
                    const BackendPanel(),
                  ],
                  const SizedBox(height: Tokens.space5),
                  const HelpPanel(),
                ],
              ),
            ),
          ),
        ],
      ),
    );
  }
}
