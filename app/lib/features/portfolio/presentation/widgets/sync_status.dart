import 'package:material_ui/material_ui.dart';

import '../../../../core/format/time.dart';
import '../../../../core/theme/app_colors.dart';
import '../../../../core/theme/tokens/tokens.dart';
import '../../domain/holding.dart';

/// "● Bitvavo · synced 2 min ago" under the screen title.
class SyncStatus extends StatelessWidget {
  const SyncStatus({super.key, required this.exchange, this.now});

  final ExchangeStatus exchange;

  /// Clock for the "ago" text; defaults to the current time.
  final DateTime? now;

  @override
  Widget build(BuildContext context) {
    final colors = AppColors.of(context);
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
        SizedBox.square(
          dimension: 6,
          child: DecoratedBox(
            decoration: BoxDecoration(
              color: dot,
              boxShadow: [BoxShadow(color: dot, blurRadius: 6)],
            ),
          ),
        ),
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
