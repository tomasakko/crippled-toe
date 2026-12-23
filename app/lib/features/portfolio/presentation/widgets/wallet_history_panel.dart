import 'package:material_ui/material_ui.dart';
import 'package:suite_ui/suite_ui.dart';

import '../../../../core/widgets/section_heading.dart';
import '../../domain/price_history.dart';
import 'price_chart.dart';

/// What the whole wallet was worth over time, from one saved value per day.
class WalletHistoryPanel extends StatelessWidget {
  const WalletHistoryPanel({super.key, required this.points});

  /// Oldest first.
  final List<PricePoint> points;

  /// One saved day and the value now would only draw a straight line.
  static const _minPoints = 3;

  @override
  Widget build(BuildContext context) {
    final hasLine = points.length >= _minPoints;
    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        const SectionHeading('VALUE OVER TIME'),
        const SizedBox(height: Tokens.space4),
        SuitePanel(
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.stretch,
            children: [
              if (hasLine) ...[
                PriceChart(
                  points: points,
                  color: SuiteColors.of(context).accent,
                  range: HistoryRange.year,
                  semanticName: 'Wallet value chart',
                ),
                const SizedBox(height: Tokens.space4),
              ],
              Text(
                hasLine
                    ? 'One value a day. Deposits and withdrawals move the line too.'
                    : 'Your first day is saved. The line appears here as more days come in.',
                key: const Key('wallet-history-note'),
                style: Theme.of(context).textTheme.bodySmall,
              ),
            ],
          ),
        ),
      ],
    );
  }
}
