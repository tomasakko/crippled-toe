import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:material_ui/material_ui.dart';
import 'package:suite_ui/suite_ui.dart';

import '../../../core/format/money.dart';
import '../domain/price_alert.dart';
import 'alerts_providers.dart';

/// Registers for push and, while the app is open, tells the user right away when an alert fires.
class AlertListener extends ConsumerWidget {
  const AlertListener({super.key, required this.child});

  final Widget child;

  static const _showFor = Duration(seconds: 8);

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    ref.watch(pushRegistrationProvider);
    ref.listen(firedAlertsProvider, (_, next) {
      final fired = next.value;
      if (fired == null) return;
      ref.read(alertsProvider.notifier).markFired(fired);
      ScaffoldMessenger.maybeOf(context)?.showSnackBar(
        SnackBar(
          duration: _showFor,
          backgroundColor: Colors.transparent,
          elevation: 0,
          content: FiredAlertNotice(alert: fired),
        ),
      );
    });
    return child;
  }
}

/// The line that tells the user an alert went off.
class FiredAlertNotice extends StatelessWidget {
  const FiredAlertNotice({super.key, required this.alert});

  final PriceAlert alert;

  @override
  Widget build(BuildContext context) => SuiteNotice(
    icon: Icons.notifications_active,
    color: SuiteColors.of(context).accent,
    text: firedAlertText(alert),
  );
}

/// "SOL is above €160.00 (now €161.50)".
String firedAlertText(PriceAlert alert) {
  final side = alert.direction == AlertDirection.above ? 'above' : 'below';
  final price = alert.triggeredPriceEur;
  return '${alert.symbol} is $side ${formatPriceEur(alert.targetEur)}${price == null ? '' : ' (now ${formatPriceEur(price)})'}';
}
