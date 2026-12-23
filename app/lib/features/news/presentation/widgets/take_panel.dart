import 'package:material_ui/material_ui.dart';
import 'package:suite_ui/suite_ui.dart';

import '../../domain/coin_news.dart';
import 'linked_text.dart';
import 'news_points.dart';

/// The AI take on a coin's news: sentiment, summary and where sources disagree,
/// or why there is no take.
class TakePanel extends StatelessWidget {
  const TakePanel({super.key, required this.news});

  /// Run in backend/src/CrippledToe.Api; the key stays on the backend.
  static const setKeyCommand = 'dotnet user-secrets set "Anthropic:ApiKey" "<your key>"';

  final CoinNews news;

  @override
  Widget build(BuildContext context) {
    final colors = SuiteColors.of(context);
    final text = Theme.of(context).textTheme;
    final take = news.take;

    return SuitePanel(
      key: const Key('take-panel'),
      tint: colors.accentAlt,
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Row(
            children: [
              Icon(Icons.auto_awesome, size: Tokens.sizeIconSm, color: colors.accentAlt),
              const SizedBox(width: Tokens.space3),
              Expanded(
                child: Text('AI TAKE', style: text.labelSmall?.copyWith(color: colors.accentAlt)),
              ),
              if (take != null)
                SentimentBadge(key: const Key('sentiment'), sentiment: take.sentiment),
            ],
          ),
          const SizedBox(height: Tokens.space5),
          ...switch (news.takeState) {
            TakeState.ready when take != null => [
              LinkedText(
                key: const Key('take-summary'),
                text: take.summary,
                links: take.links,
                style: text.bodyLarge?.copyWith(height: Tokens.fontLineHeightRelaxed),
              ),
              if (take.upsides.isNotEmpty || take.downsides.isNotEmpty) ...[
                const SizedBox(height: Tokens.space5),
                NewsPoints(upsides: take.upsides, downsides: take.downsides),
              ],
              for (final d in take.disagreements) ...[
                const SizedBox(height: Tokens.space5),
                SuiteNotice(text: 'Sources disagree: ${d.point}'),
              ],
              const SizedBox(height: Tokens.space5),
              Text(
                'Not financial advice · by ${take.model} · from the ${news.articles.length == 1 ? 'article' : '${news.articles.length} articles'} below',
                style: text.bodySmall,
              ),
            ],
            TakeState.notConfigured => [
              Text(
                'No AI take yet: the backend has no Anthropic API key. Set one in the backend folder:',
                style: text.bodyMedium,
              ),
              const SizedBox(height: Tokens.space5),
              const SuiteCodeBlock(setKeyCommand, copyTooltip: 'Copy command'),
            ],
            TakeState.noNews => [
              Text(
                'No articles about ${news.name} in the last few days, so nothing to sum up.',
                style: text.bodyMedium,
              ),
            ],
            _ => [
              SuiteNotice(
                text: 'No AI take right now: ${news.takeError ?? 'something went wrong.'}',
              ),
            ],
          },
        ],
      ),
    );
  }
}

/// ▲ POSITIVE, ● MIXED or ▼ NEGATIVE in the matching colour.
class SentimentBadge extends StatelessWidget {
  const SentimentBadge({super.key, required this.sentiment});

  final Sentiment sentiment;

  @override
  Widget build(BuildContext context) {
    final colors = SuiteColors.of(context);
    final (label, color) = switch (sentiment) {
      Sentiment.positive => ('▲ POSITIVE', colors.gain),
      Sentiment.mixed => ('● MIXED', colors.warning),
      Sentiment.negative => ('▼ NEGATIVE', colors.loss),
    };
    return SuiteBadge(label: label, color: color);
  }
}
