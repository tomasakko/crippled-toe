import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:material_ui/material_ui.dart';
import 'package:suite_ui/suite_ui.dart';

import '../../../core/api/backend_client.dart';
import '../../../core/format/money.dart';
import '../../../core/widgets/coin_badge.dart';
import '../../picks/presentation/picks_providers.dart';
import '../domain/coin_news.dart';
import 'news_providers.dart';
import 'widgets/article_tile.dart';
import 'widgets/take_panel.dart';

/// Opens a coin's news and AI take: a bottom sheet on phones, a side panel on desktop.
Future<void> showCoinNews(
  BuildContext context, {
  required String symbol,
  required String name,
  required Color color,
  String? holdingText,
}) => showSuiteSheet<void>(
  context: context,
  builder: (_) => CoinNewsSheet(symbol: symbol, name: name, color: color, holdingText: holdingText),
);

class CoinNewsSheet extends ConsumerWidget {
  const CoinNewsSheet({
    super.key,
    required this.symbol,
    required this.name,
    required this.color,
    this.holdingText,
  });

  final String symbol;
  final String name;
  final Color color;

  /// e.g. "You hold €1,840.00", shown under the title.
  final String? holdingText;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final news = ref.watch(coinNewsProvider(symbol));
    final articleCount = news.value?.articles.length;
    final subtitle = [
      ?holdingText,
      if (articleCount != null) articleCount == 1 ? '1 article' : '$articleCount articles',
    ].join(' · ');

    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        SuiteSheetHeader(
          leading: CoinBadge(label: symbol, color: color),
          title: '${name.toUpperCase()} NEWS',
          subtitle: subtitle.isEmpty ? null : subtitle,
        ),
        Expanded(
          child: switch (news) {
            AsyncValue(:final value?) => _NewsList(news: value),
            AsyncValue(:final error?) => _NewsError(
              error: error,
              onRetry: () => ref.invalidate(coinNewsProvider(symbol)),
            ),
            _ => const _Reading(),
          },
        ),
      ],
    );
  }
}

class _NewsList extends StatelessWidget {
  const _NewsList({required this.news});

  final CoinNews news;

  @override
  Widget build(BuildContext context) {
    final text = Theme.of(context).textTheme;
    final now = DateTime.now();
    return ListView(
      padding: const EdgeInsets.fromLTRB(Tokens.space55, 0, Tokens.space55, Tokens.space55),
      children: [
        TakePanel(news: news),
        _SuggestedAmount(symbol: news.symbol),
        if (news.articles.isNotEmpty) ...[
          const SizedBox(height: Tokens.space7),
          Semantics(
            header: true,
            child: Text(
              'ARTICLES',
              style: text.headlineSmall?.copyWith(
                fontSize: Tokens.fontSizeLg,
                color: SuiteColors.of(context).accent,
              ),
            ),
          ),
          const SizedBox(height: Tokens.space4),
          for (final (i, article) in news.articles.indexed) ...[
            ArticleTile(number: i + 1, article: article, now: now),
            const SizedBox(height: Tokens.space3),
          ],
        ],
      ],
    );
  }
}

class _Reading extends StatelessWidget {
  const _Reading();

  @override
  Widget build(BuildContext context) => Column(
    mainAxisAlignment: MainAxisAlignment.center,
    children: [
      const CircularProgressIndicator(),
      const SizedBox(height: Tokens.space6),
      Text('Reading the latest news…', style: Theme.of(context).textTheme.bodySmall),
    ],
  );
}

class _NewsError extends StatelessWidget {
  const _NewsError({required this.error, required this.onRetry});

  final Object error;
  final VoidCallback onRetry;

  @override
  Widget build(BuildContext context) => ListView(
    padding: const EdgeInsets.all(Tokens.space55),
    children: [
      SuiteMessagePanel(
        key: const Key('news-error'),
        icon: Icons.cloud_off,
        iconColor: SuiteColors.of(context).warning,
        title: "CAN'T LOAD THE NEWS",
        body: switch (error) {
          BackendUnavailableException(:final message, :final hint) =>
            hint == null ? message : '$message\n$hint',
          _ => 'Something went wrong: $error',
        },
        primaryLabel: 'Try again',
        onPrimary: onRetry,
      ),
    ],
  );
}

/// The pick for this coin, once the picks are in: the euro amount inside the user's rules.
class _SuggestedAmount extends ConsumerWidget {
  const _SuggestedAmount({required this.symbol});

  final String symbol;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final pick = ref.watch(pickForCoinProvider(symbol));
    if (pick == null) return const SizedBox.shrink();
    final text = Theme.of(context).textTheme;
    return Padding(
      padding: const EdgeInsets.only(top: Tokens.space5),
      child: SuitePanel(
        key: const Key('suggested-amount'),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Text('SUGGESTED · ${pick.actionLabel.toUpperCase()}', style: text.labelSmall),
            const SizedBox(height: Tokens.space2),
            Text(
              formatWholeEur(pick.suggestedEur),
              style: text.titleLarge?.copyWith(
                fontSize: Tokens.fontSize2xl,
                fontWeight: Tokens.fontWeightBold,
              ),
            ),
            const SizedBox(height: Tokens.space2),
            Text(pick.ruleNote, style: text.bodySmall),
          ],
        ),
      ),
    );
  }
}
