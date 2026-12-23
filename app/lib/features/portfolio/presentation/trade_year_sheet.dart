import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:material_ui/material_ui.dart';
import 'package:suite_ui/suite_ui.dart';

import '../../../core/config/app_config.dart';
import '../../../core/format/money.dart';
import '../../../core/format/time.dart';
import '../../../core/widgets/load_error_panel.dart';
import '../../../core/widgets/section_heading.dart';
import '../domain/trade_year.dart';
import 'portfolio_providers.dart';
import 'widgets/export_year_button.dart';

/// Opens the buys and sells per year: a bottom sheet on phones, a side panel on desktop.
Future<void> showTradeYear(BuildContext context) =>
    showSuiteSheet<void>(context: context, builder: (_) => const TradeYearSheet());

class TradeYearSheet extends ConsumerStatefulWidget {
  const TradeYearSheet({super.key});

  @override
  ConsumerState<TradeYearSheet> createState() => _TradeYearSheetState();
}

class _TradeYearSheetState extends ConsumerState<TradeYearSheet> {
  final _years = TradeYear.available(DateTime.now());
  late int _year = _years.first;

  @override
  Widget build(BuildContext context) {
    final trades = ref.watch(tradeYearProvider(_year));
    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        const SuiteSheetHeader(
          title: 'BUYS AND SELLS',
          subtitle: 'Coins traded for euros, fees included',
        ),
        Padding(
          padding: const EdgeInsets.symmetric(horizontal: Tokens.space55),
          child: SuiteChoiceChips<int>(
            semanticLabel: 'Year',
            choices: [
              for (final year in _years)
                SuiteChoice(value: year, label: '$year', key: Key('year-$year')),
            ],
            selected: _year,
            onChanged: (year) => setState(() => _year = year),
          ),
        ),
        const SizedBox(height: Tokens.space5),
        Expanded(
          child: switch (trades) {
            // Not while reloading: a refresh after an error must show that it's busy.
            AsyncValue(:final value?) => _YearList(year: value),
            AsyncValue(:final error?, isLoading: false) => SingleChildScrollView(
              padding: const EdgeInsets.symmetric(horizontal: Tokens.space55),
              child: LoadErrorPanel(
                title: "CAN'T READ YOUR TRADES",
                error: error,
                onRetry: () => ref.invalidate(tradeYearProvider(_year)),
              ),
            ),
            _ => const Center(child: CircularProgressIndicator()),
          },
        ),
      ],
    );
  }
}

class _YearList extends StatelessWidget {
  const _YearList({required this.year});

  final TradeYear year;

  @override
  Widget build(BuildContext context) {
    final text = Theme.of(context).textTheme;
    return CustomScrollView(
      slivers: [
        SliverPadding(
          padding: const EdgeInsets.symmetric(horizontal: Tokens.space55),
          sliver: SliverList.list(
            children: [
              for (final warning in year.warnings) ...[
                SuiteNotice(text: warning),
                const SizedBox(height: Tokens.space4),
              ],
              SuitePanel(
                child: Row(
                  children: [
                    _Total('Bought', year.spentEur, key: const Key('year-bought')),
                    _Total('Sold', year.receivedEur, key: const Key('year-sold')),
                    _Total('Fees', year.feesEur, key: const Key('year-fees')),
                  ],
                ),
              ),
              // Demo mode has no backend to make the file.
              if (!AppConfig.demoData) ...[
                const SizedBox(height: Tokens.space5),
                // A new button per year, so "saved" never shows for another one.
                ExportYearButton(key: ValueKey(year.year), year: year.year),
              ],
              const SizedBox(height: Tokens.space7),
              if (year.trades.isEmpty)
                Text(
                  'No buys or sells in ${year.year}.',
                  key: const Key('no-trades'),
                  style: text.bodyMedium,
                )
              else ...[
                const SectionHeading('PER COIN'),
                const SizedBox(height: Tokens.space4),
                for (final coin in year.coins) _CoinTotalsRow(coin: coin),
                const SizedBox(height: Tokens.space7),
                const SectionHeading('ALL TRADES'),
                const SizedBox(height: Tokens.space4),
              ],
            ],
          ),
        ),
        SliverPadding(
          padding: const EdgeInsets.fromLTRB(Tokens.space55, 0, Tokens.space55, Tokens.space7),
          sliver: SliverList.builder(
            itemCount: year.trades.length,
            itemBuilder: (context, i) => _TradeRow(trade: year.trades[i]),
          ),
        ),
      ],
    );
  }
}

class _Total extends StatelessWidget {
  const _Total(this.label, this.euros, {super.key});

  final String label;
  final double euros;

  @override
  Widget build(BuildContext context) {
    final text = Theme.of(context).textTheme;
    return Expanded(
      child: MergeSemantics(
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Text(label.toUpperCase(), style: text.labelSmall),
            const SizedBox(height: Tokens.space1),
            Text(formatEur(euros), style: text.titleMedium),
          ],
        ),
      ),
    );
  }
}

class _CoinTotalsRow extends StatelessWidget {
  const _CoinTotalsRow({required this.coin});

  final CoinTotals coin;

  @override
  Widget build(BuildContext context) {
    final averagePrice = coin.averageBuyPriceEur;
    return Column(
      children: [
        if (averagePrice != null)
          _Row(
            title: coin.symbol,
            subtitle: 'Bought ${formatUnits(coin.boughtAmount)}',
            value: formatEur(coin.spentEur),
            detail: 'on average ${formatPriceEur(averagePrice)}',
          ),
        if (coin.soldAmount > 0)
          _Row(
            title: coin.symbol,
            subtitle: 'Sold ${formatUnits(coin.soldAmount)}',
            value: formatEur(coin.receivedEur),
            detail: 'received',
          ),
      ],
    );
  }
}

class _TradeRow extends StatelessWidget {
  const _TradeRow({required this.trade});

  final Trade trade;

  @override
  Widget build(BuildContext context) => _Row(
    title: '${trade.isBuy ? 'Bought' : 'Sold'} ${trade.symbol}',
    subtitle: '${formatDayAndTime(trade.at)} · ${trade.exchange}',
    value: formatEur(trade.totalEur),
    detail: formatAmount(trade.amount, trade.symbol),
  );
}

/// Two lines on the left, two on the right.
class _Row extends StatelessWidget {
  const _Row({
    required this.title,
    required this.subtitle,
    required this.value,
    required this.detail,
  });

  final String title;
  final String subtitle;
  final String value;
  final String detail;

  @override
  Widget build(BuildContext context) {
    final text = Theme.of(context).textTheme;
    return Padding(
      padding: const EdgeInsets.only(bottom: Tokens.space5),
      child: MergeSemantics(
        child: Row(
          children: [
            Expanded(
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Text(title, style: text.titleMedium),
                  Text(subtitle, style: text.bodySmall),
                ],
              ),
            ),
            const SizedBox(width: Tokens.space4),
            Column(
              crossAxisAlignment: CrossAxisAlignment.end,
              children: [
                Text(value, style: text.titleMedium),
                Text(detail, style: text.bodySmall),
              ],
            ),
          ],
        ),
      ),
    );
  }
}
