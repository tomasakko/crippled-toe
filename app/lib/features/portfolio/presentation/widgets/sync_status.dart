import 'package:material_ui/material_ui.dart';
import 'package:suite_ui/suite_ui.dart';

import '../../../../core/format/time.dart';
import '../../domain/holding.dart';

/// "● Bitvavo · synced 2 min ago" under the screen title.
class SyncStatus extends StatelessWidget {
  const SyncStatus({super.key, required this.exchange, this.now});

  final ExchangeStatus exchange;

  /// Clock for the "ago" text; defaults to the current time.
  final DateTime? now;

  @override
  Widget build(BuildContext context) {
    final colors = SuiteColors.of(context);
    final synced = exchange.syncedAt;
    final (dot, label) = switch (exchange.state) {
      ExchangeState.connected => (
        colors.gain,
        synced == null ? 'connected' : 'synced ${formatAgo(synced, now ?? DateTime.now())}',
      ),
      ExchangeState.error => (colors.warning, 'sync failed'),
      ExchangeState.notConfigured => (colors.textMuted, 'not connected'),
    };
    return Row(
      mainAxisSize: MainAxisSize.min,
      children: [
        SuiteStatusDot(color: dot),
        const SizedBox(width: Tokens.space3),
        Flexible(
          child: Text(
            '${exchange.name} · $label',
            style: Theme.of(context).textTheme.bodySmall,
            overflow: TextOverflow.ellipsis,
          ),
        ),
      ],
    );
  }
}

/// "● LIVE" next to the sync status while prices stream in.
class LiveBadge extends StatelessWidget {
  const LiveBadge({super.key});

  @override
  Widget build(BuildContext context) {
    final gain = SuiteColors.of(context).gain;
    return Semantics(
      label: 'Prices are live',
      excludeSemantics: true,
      child: SuiteBadge(
        key: const Key('live-badge'),
        label: 'LIVE',
        color: gain,
        leading: SuiteStatusDot(color: gain),
      ),
    );
  }
}
