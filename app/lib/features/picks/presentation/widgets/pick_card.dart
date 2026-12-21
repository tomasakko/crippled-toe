import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:material_ui/material_ui.dart';
import 'package:suite_ui/suite_ui.dart';

import '../../../../core/format/money.dart';
import '../../../../core/theme/coin_colors.dart';
import '../../../../core/widgets/coin_badge.dart';
import '../../../news/presentation/news_providers.dart';
import '../../../news/presentation/widgets/news_points.dart';
import '../../domain/pick.dart';

/// One pick, tinted in its coin's colour: what to do, the euro amount, why, the other side,
/// how sure it is and the articles it leans on.
class PickCard extends ConsumerWidget {
  const PickCard({super.key, required this.pick});

  final Pick pick;

  static const _confidenceShare = {
    PickConfidence.low: 1 / 3,
    PickConfidence.medium: 2 / 3,
    PickConfidence.high: 1.0,
  };

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final colors = SuiteColors.of(context);
    final text = Theme.of(context).textTheme;
    final color = coinColor(pick.symbol);
    final (arrow, tone) = switch (pick) {
      Pick(action: PickAction.hold, isHeld: false) => ('●', colors.warning),
      Pick(action: PickAction.hold) => ('▼', colors.loss),
      Pick(isHeld: true) => ('▲', colors.gain),
      _ => ('●', colors.accent),
    };
    final sourceCount = pick.sources.length;

    return SuitePanel(
      key: Key('pick-${pick.symbol}'),
      tint: color,
      cut: Tokens.cutMd,
      padding: const EdgeInsets.all(Tokens.space5),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Row(
            children: [
              CoinBadge(label: pick.symbol, color: color),
              const SizedBox(width: Tokens.space4),
              Expanded(
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Text(
                      pick.symbol,
                      style: text.titleMedium?.copyWith(fontSize: Tokens.fontSizeMdPlus),
                    ),
                    Text(pick.name, style: text.bodySmall),
                  ],
                ),
              ),
              SuiteBadge(label: '$arrow ${pick.actionLabel}', color: tone),
            ],
          ),
          const SizedBox(height: Tokens.space4),
          Text('Suggested', style: text.labelSmall),
          Text(
            formatWholeEur(pick.suggestedEur),
            key: Key('pick-amount-${pick.symbol}'),
            style: text.titleLarge?.copyWith(
              fontSize: Tokens.fontSize2xl,
              fontWeight: Tokens.fontWeightBold,
              color: pick.suggestedEur > 0 ? colors.text : colors.textMuted,
            ),
          ),
          const SizedBox(height: Tokens.space3),
          Text(pick.reason, style: text.bodyMedium?.copyWith(height: Tokens.fontLineHeightRelaxed)),
          if (pick.goodNews.isNotEmpty || pick.badNews.isNotEmpty) ...[
            const SizedBox(height: Tokens.space4),
            NewsPoints(upsides: pick.goodNews, downsides: pick.badNews),
          ],
          const SizedBox(height: Tokens.space3),
          Text(pick.ruleNote, style: text.bodySmall),
          const SizedBox(height: Tokens.space4),
          SuiteNotice(
            text: 'Counterpoint: ${pick.counterpoint}',
            icon: Icons.balance,
            color: colors.accentAlt,
          ),
          const SizedBox(height: Tokens.space4),
          Row(
            children: [
              Text('Confidence', style: text.labelSmall),
              const SizedBox(width: Tokens.space3),
              Expanded(
                child: Semantics(
                  label: 'Confidence ${pick.confidence.name}',
                  child: LinearProgressIndicator(value: _confidenceShare[pick.confidence]),
                ),
              ),
              const SizedBox(width: Tokens.space3),
              Text(
                '$sourceCount ${sourceCount == 1 ? 'source' : 'sources'}',
                style: text.labelSmall,
              ),
            ],
          ),
          for (final source in pick.sources)
            InkWell(
              onTap: () => ref.read(openLinkProvider)(source.url),
              child: Padding(
                padding: const EdgeInsets.symmetric(vertical: Tokens.space2),
                child: Text(
                  '${source.source} · ${source.title}',
                  maxLines: 1,
                  overflow: TextOverflow.ellipsis,
                  style: text.bodySmall?.copyWith(color: colors.accent),
                ),
              ),
            ),
        ],
      ),
    );
  }
}
