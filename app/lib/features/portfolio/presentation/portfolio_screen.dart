import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:material_ui/material_ui.dart';

import '../../../core/format/money.dart';
import '../../../core/theme/app_colors.dart';
import '../../../core/theme/coin_colors.dart';
import '../../../core/theme/tokens/tokens.dart';
import '../../../core/widgets/cyber_panel.dart';
import '../domain/holding.dart';
import 'portfolio_providers.dart';

/// Phase 2 skeleton of the portfolio overview: total plus coin rows from
/// sample data. Phase 3 builds the approved design (P&L headline, donut,
/// 1D/1W/1Y) on top of the real Bitvavo data.
class PortfolioScreen extends ConsumerWidget {
  const PortfolioScreen({super.key});

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final portfolio = ref.watch(portfolioProvider);
    return Scaffold(
      appBar: AppBar(title: const Text('PORTFOLIO')),
      body: switch (portfolio) {
        AsyncData(:final value) => _PortfolioList(portfolio: value),
        AsyncError(:final error) => Center(child: Text('Could not load your portfolio.\n$error')),
        _ => const Center(child: CircularProgressIndicator()),
      },
    );
  }
}

class _PortfolioList extends StatelessWidget {
  const _PortfolioList({required this.portfolio});

  final Portfolio portfolio;

  @override
  Widget build(BuildContext context) {
    final text = Theme.of(context).textTheme;
    return ListView(
      padding: const EdgeInsets.all(Tokens.space6),
      children: [
        Text('TOTAL VALUE', style: text.labelSmall),
        const SizedBox(height: Tokens.space2),
        Text(
          formatEur(portfolio.totalEur),
          key: const Key('portfolio-total'),
          style: text.displayMedium?.copyWith(
            fontFamily: Tokens.fontFamilyBody,
            fontWeight: Tokens.fontWeightBold,
            shadows: const [Tokens.textShadowGlowHero],
          ),
        ),
        const SizedBox(height: Tokens.space7),
        for (final (i, holding) in portfolio.holdings.indexed) ...[
          _HoldingRow(
            holding: holding,
            color: coinColor(holding.symbol, fallbackIndex: i),
          ),
          const SizedBox(height: Tokens.space4),
        ],
      ],
    );
  }
}

class _HoldingRow extends StatelessWidget {
  const _HoldingRow({required this.holding, required this.color});

  final Holding holding;
  final Color color;

  @override
  Widget build(BuildContext context) {
    final colors = AppColors.of(context);
    final text = Theme.of(context).textTheme;
    final up = holding.change24hPercent >= 0;
    return CyberPanel(
      tint: color,
      cut: Tokens.cutMd,
      padding: const EdgeInsets.symmetric(horizontal: Tokens.space6, vertical: Tokens.space5),
      child: Row(
        children: [
          Expanded(
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Text(holding.symbol, style: text.titleMedium),
                Text(holding.name, style: text.bodySmall),
              ],
            ),
          ),
          Column(
            crossAxisAlignment: CrossAxisAlignment.end,
            children: [
              Text(formatEur(holding.valueEur), style: text.titleMedium),
              Text(
                formatChange(holding.change24hPercent),
                style: text.bodySmall?.copyWith(color: up ? colors.gain : colors.loss),
              ),
            ],
          ),
        ],
      ),
    );
  }
}
