import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:material_ui/material_ui.dart';
import 'package:suite_ui/suite_ui.dart';

import '../../../core/api/backend_client.dart';
import '../../../core/format/money.dart';
import '../../../core/widgets/coin_badge.dart';
import '../domain/holding.dart';
import '../domain/price_history.dart';
import 'portfolio_providers.dart';
import 'widgets/price_chart.dart';

/// Opens a coin's price chart: a bottom sheet on phones, a side panel on desktop.
Future<void> showPriceChart(
  BuildContext context, {
  required Holding holding,
  required Color color,
  required HistoryRange range,
}) => showSuiteSheet<void>(
  context: context,
  builder: (_) => PriceChartSheet(holding: holding, color: color, initialRange: range),
);

class PriceChartSheet extends ConsumerStatefulWidget {
  const PriceChartSheet({
    super.key,
    required this.holding,
    required this.color,
    required this.initialRange,
  });

  final Holding holding;
  final Color color;
  final HistoryRange initialRange;

  @override
  ConsumerState<PriceChartSheet> createState() => _PriceChartSheetState();
}

class _PriceChartSheetState extends ConsumerState<PriceChartSheet> {
  late HistoryRange _range = widget.initialRange;

  @override
  Widget build(BuildContext context) {
    final holding = widget.holding;
    final key = (symbols: holding.symbol, range: _range);
    final history = ref.watch(priceHistoryProvider(key));
    final livePrice =
        ref.watch(livePricesProvider.select((live) => live.value?[holding.symbol]?.priceEur)) ??
        holding.priceEur;

    return Column(
      mainAxisSize: MainAxisSize.min,
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        SuiteSheetHeader(
          leading: CoinBadge(label: holding.symbol, color: widget.color),
          title: '${holding.name.toUpperCase()} PRICE',
          subtitle: holding.valueEur == null ? null : 'You hold ${formatEur(holding.valueEur!)}',
        ),
        Flexible(
          child: SingleChildScrollView(
            padding: const EdgeInsets.fromLTRB(Tokens.space55, 0, Tokens.space55, Tokens.space7),
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.stretch,
              children: [
                SuiteSegmentedControl<HistoryRange>(
                  semanticLabel: 'Chart range',
                  segments: [
                    for (final range in HistoryRange.values)
                      SuiteSegment(
                        value: range,
                        label: range.label,
                        key: Key('range-${range.label}'),
                      ),
                  ],
                  selected: _range,
                  onChanged: (range) => setState(() => _range = range),
                ),
                const SizedBox(height: Tokens.space6),
                switch (history) {
                  AsyncValue(:final value?) => _Chart(
                    points: endingAtLivePrice(
                      value[holding.symbol] ?? const [],
                      livePrice,
                      DateTime.now(),
                    ),
                    color: widget.color,
                    range: _range,
                    name: holding.name,
                  ),
                  AsyncValue(:final error?) => SuiteMessagePanel(
                    icon: Icons.cloud_off,
                    iconColor: SuiteColors.of(context).warning,
                    title: "CAN'T LOAD THE CHART",
                    body: error is BackendUnavailableException
                        ? error.message
                        : 'Something went wrong: $error',
                    primaryLabel: 'Try again',
                    onPrimary: () => ref.invalidate(priceHistoryProvider(key)),
                  ),
                  _ => const SizedBox(
                    height: Tokens.sizeChartHeight,
                    child: Center(child: CircularProgressIndicator()),
                  ),
                },
              ],
            ),
          ),
        ),
      ],
    );
  }
}

class _Chart extends StatelessWidget {
  const _Chart({
    required this.points,
    required this.color,
    required this.range,
    required this.name,
  });

  final List<PricePoint> points;
  final Color color;
  final HistoryRange range;
  final String name;

  @override
  Widget build(BuildContext context) {
    final text = Theme.of(context).textTheme;
    if (points.length < 2) {
      return SizedBox(
        height: Tokens.sizeChartHeight,
        child: Center(
          child: Text(
            'Bitvavo has no price history for $name.',
            key: const Key('chart-empty'),
            style: text.bodyMedium,
            textAlign: TextAlign.center,
          ),
        ),
      );
    }

    final colors = SuiteColors.of(context);
    final first = points.first.priceEur;
    final change = (points.last.priceEur / first - 1) * 100;
    final (:low, :high) = priceBounds(points);

    Widget stat(String label, String value, {Color? color, Key? key}) => Expanded(
      child: MergeSemantics(
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Text(label.toUpperCase(), style: text.labelSmall),
            const SizedBox(height: Tokens.space1),
            Text(
              value,
              key: key,
              style: text.titleMedium?.copyWith(color: color),
            ),
          ],
        ),
      ),
    );

    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        PriceChart(points: points, color: color, range: range),
        const SizedBox(height: Tokens.space6),
        Row(
          children: [
            stat(
              'Change ${range.label}',
              formatChange(change),
              color: change >= 0 ? colors.gain : colors.loss,
              key: const Key('chart-change'),
            ),
            stat('High', formatPriceEur(high), key: const Key('chart-high')),
            stat('Low', formatPriceEur(low), key: const Key('chart-low')),
          ],
        ),
      ],
    );
  }
}
