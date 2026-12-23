import 'package:flutter/foundation.dart';
import 'package:flutter/semantics.dart';
import 'package:material_ui/material_ui.dart';
import 'package:suite_ui/suite_ui.dart';

import '../../../../core/format/money.dart';
import '../../../../core/format/time.dart';
import '../../../../core/theme/coin_colors.dart';
import '../../../../core/widgets/coin_badge.dart';
import '../../domain/price_alert.dart';

/// One alert, tinted in its coin's colour: the rule, how far the price is
/// from it (or when it fired) and an on/off switch.
class AlertTile extends StatelessWidget {
  const AlertTile({
    super.key,
    required this.alert,
    required this.nowEur,
    required this.onSwitch,
    required this.onDelete,
    this.now,
  });

  final PriceAlert alert;

  /// The coin's current price, when known.
  final double? nowEur;
  final ValueChanged<bool> onSwitch;

  /// Deletes the alert; the tile stays when that fails.
  final AsyncCallback onDelete;

  /// The current time, for "fired 2 h ago"; tests pin it.
  final DateTime? now;

  String get ruleText =>
      '${alert.direction == AlertDirection.above ? '▲ Above' : '▼ Below'} ${formatPriceEur(alert.targetEur)}';

  String get statusText {
    final firedAt = alert.triggeredAt;
    if (firedAt != null) {
      final price = alert.triggeredPriceEur;
      return 'Hit ${formatAgo(firedAt, now ?? DateTime.now())}${price == null ? '' : ' at ${formatPriceEur(price)}'}';
    }
    final current = nowEur;
    if (current == null || current <= 0) return 'Waiting for the price';
    final distance = ((alert.targetEur / current - 1) * 100).abs().toStringAsFixed(1);
    return 'Now ${formatPriceEur(current)} · $distance% away';
  }

  @override
  Widget build(BuildContext context) {
    final text = Theme.of(context).textTheme;
    final color = coinColor(alert.symbol);
    final label = 'Alert ${alert.symbol} $ruleText';
    return Dismissible(
      key: ValueKey('dismiss-${alert.id}'),
      direction: DismissDirection.endToStart,
      // The list drops the tile once the alert is gone, so the swipe itself never does.
      confirmDismiss: (_) async {
        await onDelete();
        return false;
      },
      child: Semantics(
        customSemanticsActions: {CustomSemanticsAction(label: 'Delete $label'): onDelete},
        child: SuitePanel(
          tint: color,
          cut: Tokens.cutMd,
          padding: const EdgeInsets.symmetric(horizontal: Tokens.space5, vertical: Tokens.space3),
          child: Row(
            children: [
              Expanded(
                child: MergeSemantics(
                  child: Row(
                    children: [
                      CoinBadge(label: alert.symbol, color: color),
                      const SizedBox(width: Tokens.space5),
                      Expanded(
                        child: Column(
                          crossAxisAlignment: CrossAxisAlignment.start,
                          children: [
                            Text(
                              ruleText,
                              style: text.titleMedium?.copyWith(fontSize: Tokens.fontSizeMdPlus),
                            ),
                            const SizedBox(height: Tokens.space1),
                            Text(
                              statusText,
                              overflow: TextOverflow.ellipsis,
                              style: text.bodySmall,
                            ),
                          ],
                        ),
                      ),
                    ],
                  ),
                ),
              ),
              SuiteSwitch(
                key: Key('switch-${alert.id}'),
                value: alert.isEnabled,
                onChanged: onSwitch,
                semanticLabel: label,
              ),
            ],
          ),
        ),
      ),
    );
  }
}
