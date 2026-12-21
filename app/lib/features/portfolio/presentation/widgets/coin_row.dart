import 'package:material_ui/material_ui.dart';
import 'package:suite_ui/suite_ui.dart';

import '../../../../core/format/money.dart';
import '../../../../core/widgets/coin_badge.dart';
import '../../domain/holding.dart';
import '../../domain/price_history.dart';
import 'price_chart.dart';

/// One coin in "Your coins": tinted in the coin's colour, amount on the left,
/// its price line for the period, euro value and change on the right.
/// Tapping the row opens its price chart.
class CoinRow extends StatelessWidget {
  const CoinRow({
    super.key,
    required this.holding,
    required this.color,
    required this.period,
    this.history = const [],
    this.onOpenChart,
    this.onOpenNews,
  });

  final Holding holding;
  final Color color;
  final ChangePeriod period;

  /// The price over [period], oldest first; no line with fewer than two points.
  final List<PricePoint> history;

  /// Opens the coin's price chart; the row isn't tappable when null.
  final VoidCallback? onOpenChart;

  /// Opens the coin's news and AI take; no news button when null.
  final VoidCallback? onOpenNews;

  @override
  Widget build(BuildContext context) {
    final colors = SuiteColors.of(context);
    final text = Theme.of(context).textTheme;
    final value = holding.valueEur;
    final pct = holding.changePercent(period);
    final amount = formatAmount(holding.amount, holding.symbol);
    final staked = holding.staked > 0 ? ' · ${formatUnits(holding.staked)} staked' : '';

    return _RowFrame(
      tint: color,
      badge: holding.symbol,
      title: holding.name,
      subtitle: '$amount$staked',
      value: value == null ? 'No € price' : formatEur(value),
      valueStyle: value == null ? text.bodySmall : null,
      chart: holding.hasPrice
          ? (width) => PriceSparkline(points: history, color: color, width: width)
          : null,
      onTap: onOpenChart,
      tapHint: 'Price chart',
      action: onOpenNews == null
          ? null
          : SuiteIconButton(
              key: Key('news-${holding.symbol}'),
              icon: Icons.article_outlined,
              label: 'News and AI take for ${holding.name}',
              onPressed: onOpenNews,
            ),
      trailing: Text(
        pct == null ? '—' : formatChange(pct),
        style: text.labelMedium?.copyWith(
          fontSize: Tokens.fontSizeMd,
          fontWeight: Tokens.fontWeightSemibold,
          color: pct == null
              ? colors.textMuted
              : pct >= 0
              ? colors.gain
              : colors.loss,
        ),
      ),
    );
  }
}

/// Euros on the exchange that aren't invested yet.
class CashRow extends StatelessWidget {
  const CashRow({super.key, required this.cashEur});

  final double cashEur;

  @override
  Widget build(BuildContext context) {
    final colors = SuiteColors.of(context);
    return _RowFrame(
      tint: null,
      badge: '€',
      badgeColor: colors.accent,
      title: 'Euro cash',
      subtitle: 'Ready to invest',
      value: formatEur(cashEur),
      trailing: const SizedBox.shrink(),
    );
  }
}

/// Room for badge, name, price line and value side by side.
const _inlineChartMinWidth = 5 * Tokens.sizeSparklineWidth;

class _RowFrame extends StatelessWidget {
  const _RowFrame({
    required this.tint,
    required this.badge,
    required this.title,
    required this.subtitle,
    required this.value,
    required this.trailing,
    this.badgeColor,
    this.valueStyle,
    this.chart,
    this.onTap,
    this.tapHint,
    this.action,
  });

  final Color? tint;
  final String badge;
  final Color? badgeColor;
  final String title;
  final String subtitle;
  final String value;
  final TextStyle? valueStyle;
  final Widget trailing;

  /// A price line of the given width: between the title and the value, or
  /// across the row under them when the row is too narrow for that.
  final Widget Function(double width)? chart;
  final VoidCallback? onTap;

  /// What tapping does, for screen readers.
  final String? tapHint;

  /// A button at the far end, outside the row's merged semantics.
  final Widget? action;

  @override
  Widget build(BuildContext context) {
    final colors = SuiteColors.of(context);
    final text = Theme.of(context).textTheme;
    final action = this.action;
    final chart = this.chart;
    final onTap = this.onTap;
    final panel = SuitePanel(
      tint: tint,
      cut: Tokens.cutMd,
      padding: const EdgeInsets.symmetric(horizontal: Tokens.space5, vertical: Tokens.space4),
      child: Row(
        children: [
          Expanded(
            child: LayoutBuilder(
              builder: (context, constraints) {
                final inlineChart = constraints.maxWidth >= _inlineChartMinWidth;
                final row = Row(
                  children: [
                    CoinBadge(label: badge, color: badgeColor ?? tint ?? colors.accent),
                    const SizedBox(width: Tokens.space5),
                    Expanded(
                      child: Column(
                        crossAxisAlignment: CrossAxisAlignment.start,
                        children: [
                          Text(
                            title,
                            overflow: TextOverflow.ellipsis,
                            style: text.titleMedium?.copyWith(fontSize: Tokens.fontSizeMdPlus),
                          ),
                          const SizedBox(height: Tokens.space1),
                          Text(subtitle, overflow: TextOverflow.ellipsis, style: text.bodySmall),
                        ],
                      ),
                    ),
                    if (chart != null && inlineChart) ...[
                      const SizedBox(width: Tokens.space4),
                      chart(Tokens.sizeSparklineWidth),
                    ],
                    const SizedBox(width: Tokens.space4),
                    Column(
                      crossAxisAlignment: CrossAxisAlignment.end,
                      children: [
                        Text(value, style: valueStyle ?? text.titleMedium),
                        const SizedBox(height: Tokens.space1),
                        trailing,
                      ],
                    ),
                  ],
                );
                return MergeSemantics(
                  child: chart == null || inlineChart
                      ? row
                      : Column(
                          crossAxisAlignment: CrossAxisAlignment.stretch,
                          children: [
                            row,
                            const SizedBox(height: Tokens.space4),
                            chart(constraints.maxWidth),
                          ],
                        ),
                );
              },
            ),
          ),
          if (action != null) ...[const SizedBox(width: Tokens.space5), action],
        ],
      ),
    );
    if (onTap == null) return panel;
    return Semantics(
      button: true,
      hint: tapHint,
      child: Material(
        type: MaterialType.transparency,
        child: InkWell(
          customBorder: SuiteStyle.of(context).panelShape(cut: Tokens.cutMd),
          onTap: onTap,
          child: panel,
        ),
      ),
    );
  }
}
