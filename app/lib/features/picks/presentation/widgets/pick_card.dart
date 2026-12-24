import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:material_ui/material_ui.dart';
import 'package:suite_ui/suite_ui.dart';

import '../../../../core/format/money.dart';
import '../../../../core/theme/coin_colors.dart';
import '../../../../core/widgets/coin_badge.dart';
import '../../../news/domain/coin_news.dart';
import '../../../news/presentation/news_providers.dart';
import '../../../news/presentation/widgets/news_points.dart';
import '../../../news/presentation/widgets/take_panel.dart';
import '../../domain/pick.dart';

/// One pick, tinted in its coin's colour. Starts as a preview with only the coin and the verdict;
/// a tap opens the amount, the news behind it and the articles.
class PickCard extends StatefulWidget {
  const PickCard({super.key, required this.pick});

  final Pick pick;

  @override
  State<PickCard> createState() => _PickCardState();
}

class _PickCardState extends State<PickCard> {
  bool _isExpanded = false;

  @override
  Widget build(BuildContext context) {
    final pick = widget.pick;
    return SuitePanel(
      key: Key('pick-${pick.symbol}'),
      tint: coinColor(pick.symbol),
      cut: Tokens.cutMd,
      padding: EdgeInsets.zero,
      child: AnimatedSize(
        duration: Tokens.motionDurationFast,
        alignment: Alignment.topCenter,
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.stretch,
          children: [
            _PickPreview(
              pick: pick,
              isExpanded: _isExpanded,
              onTap: () => setState(() => _isExpanded = !_isExpanded),
            ),
            if (_isExpanded)
              Padding(
                padding: const EdgeInsets.fromLTRB(Tokens.space5, 0, Tokens.space5, Tokens.space5),
                child: _PickDetails(pick: pick),
              ),
          ],
        ),
      ),
    );
  }
}

/// The always visible part: the coin, what to do and whether the news is mixed.
class _PickPreview extends StatelessWidget {
  const _PickPreview({required this.pick, required this.isExpanded, required this.onTap});

  static const _halfTurn = 0.5;

  final Pick pick;
  final bool isExpanded;
  final VoidCallback onTap;

  @override
  Widget build(BuildContext context) {
    final colors = SuiteColors.of(context);
    final text = Theme.of(context).textTheme;
    final (arrow, tone) = switch (pick) {
      Pick(action: PickAction.hold, isHeld: false) => ('●', colors.warning),
      Pick(action: PickAction.hold) => ('▼', colors.loss),
      Pick(isHeld: true) => ('▲', colors.gain),
      _ => ('●', colors.accent),
    };

    return Semantics(
      button: true,
      expanded: isExpanded,
      child: Material(
        type: MaterialType.transparency,
        child: InkWell(
          key: Key('pick-toggle-${pick.symbol}'),
          customBorder: SuiteStyle.of(context).panelShape(cut: Tokens.cutMd),
          onTap: onTap,
          child: Padding(
            padding: const EdgeInsets.all(Tokens.space5),
            child: Row(
              children: [
                CoinBadge(label: pick.symbol, color: coinColor(pick.symbol)),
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
                Column(
                  crossAxisAlignment: CrossAxisAlignment.end,
                  children: [
                    SuiteBadge(label: '$arrow ${pick.actionLabel}', color: tone),
                    if (pick.sentiment == Sentiment.mixed) ...[
                      const SizedBox(height: Tokens.space2),
                      const SentimentBadge(sentiment: Sentiment.mixed),
                    ],
                  ],
                ),
                const SizedBox(width: Tokens.space3),
                AnimatedRotation(
                  turns: isExpanded ? _halfTurn : 0,
                  duration: Tokens.motionDurationFast,
                  child: Icon(Icons.expand_more, size: Tokens.sizeIconLg, color: colors.textMuted),
                ),
              ],
            ),
          ),
        ),
      ),
    );
  }
}

/// The opened part: the euro amount, why, the other side, how sure it is and the articles.
class _PickDetails extends ConsumerWidget {
  const _PickDetails({required this.pick});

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
    final sourceCount = pick.sources.length;

    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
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
            Text('$sourceCount ${sourceCount == 1 ? 'source' : 'sources'}', style: text.labelSmall),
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
    );
  }
}
