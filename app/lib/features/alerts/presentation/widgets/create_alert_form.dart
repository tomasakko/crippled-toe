import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:material_ui/material_ui.dart';

import '../alerts_providers.dart';
import 'new_alert_form.dart';

/// The new-alert form with the user's coins and live prices, saving to their alerts.
class CreateAlertForm extends ConsumerWidget {
  const CreateAlertForm({super.key, required this.onCreated});

  final VoidCallback onCreated;

  @override
  Widget build(BuildContext context, WidgetRef ref) => NewAlertForm(
    coins: ref.watch(alertCoinChoicesProvider),
    prices: {
      for (final tick in (ref.watch(alertPricesProvider).value ?? const {}).values)
        tick.symbol: tick.priceEur,
    },
    onSave: (symbol, direction, target) async {
      await ref
          .read(alertsProvider.notifier)
          .create(symbol: symbol, direction: direction, targetEur: target);
      if (context.mounted) onCreated();
    },
  );
}
