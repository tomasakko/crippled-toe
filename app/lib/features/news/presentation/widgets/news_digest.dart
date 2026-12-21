import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:material_ui/material_ui.dart';
import 'package:suite_ui/suite_ui.dart';

import '../../../../core/widgets/coin_badge.dart';
import '../../../../core/widgets/split_wrap.dart';
import '../../domain/coin_news.dart';
import '../news_providers.dart';
import 'linked_text.dart';
import 'take_panel.dart';

/// A coin in the digest.
typedef DigestCoin = ({String symbol, String name, Color color});

/// "News on your coins": the AI take in short per coin, or the newest headline
/// when there's no take.
class NewsDigest extends StatelessWidget {
  const NewsDigest({super.key, required this.coins, required this.onOpen});

  /// Reading every coin's news at once would burst the news sources.
  static const parallelReads = 2;
  static const summaryMaxLines = 4;

  final List<DigestCoin> coins;

  /// Opens the full news for a coin.
  final void Function(DigestCoin coin) onOpen;

  @override
  Widget build(BuildContext context) {
    final colors = SuiteColors.of(context);
    final text = Theme.of(context).textTheme;
    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        Text(
          'NEWS ON YOUR COINS',
          style: text.headlineSmall?.copyWith(fontSize: Tokens.fontSizeLg, color: colors.accent),
        ),
        const SizedBox(height: Tokens.space4),
        SplitWrap(
          children: [
            for (final (i, coin) in coins.indexed)
              _DigestCard(
                coin: coin,
                before: [for (final c in coins.take(i)) c.symbol],
                onOpen: () => onOpen(coin),
              ),
          ],
        ),
      ],
    );
  }
}

class _DigestCard extends ConsumerWidget {
  const _DigestCard({required this.coin, required this.before, required this.onOpen});

  final DigestCoin coin;

  /// Coins listed above this one; it waits while [NewsDigest.parallelReads] of them are still loading.
  final List<String> before;
  final VoidCallback onOpen;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final text = Theme.of(context).textTheme;
    final loadingBefore = before.where((s) => ref.watch(coinNewsProvider(s)).isLoading).length;
    final news = loadingBefore >= NewsDigest.parallelReads
        ? const AsyncLoading<CoinNews>()
        : ref.watch(coinNewsProvider(coin.symbol));
    final take = news.value?.take;
    final (summary, links) = switch (news) {
      AsyncValue(:final value?) => _summary(value),
      AsyncValue(hasError: true) => ("Couldn't read the news right now.", const <SummaryLink>[]),
      _ => ('Reading the latest news…', const <SummaryLink>[]),
    };

    return SuitePanel(
      key: Key('digest-${coin.symbol}'),
      tint: coin.color,
      cut: Tokens.cutMd,
      padding: const EdgeInsets.all(Tokens.space5),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Row(
            children: [
              CoinBadge(label: coin.symbol, color: coin.color),
              const SizedBox(width: Tokens.space5),
              Expanded(
                child: Text(
                  coin.name,
                  overflow: TextOverflow.ellipsis,
                  style: text.titleMedium?.copyWith(fontSize: Tokens.fontSizeMdPlus),
                ),
              ),
              if (take != null) SentimentBadge(sentiment: take.sentiment),
            ],
          ),
          const SizedBox(height: Tokens.space4),
          LinkedText(
            text: summary,
            links: links,
            maxLines: NewsDigest.summaryMaxLines,
            style: text.bodyMedium?.copyWith(height: Tokens.fontLineHeightRelaxed),
          ),
          Align(
            alignment: AlignmentDirectional.centerEnd,
            child: TextButton(
              key: Key('digest-open-${coin.symbol}'),
              onPressed: onOpen,
              child: Text(switch (news.value?.articles.length) {
                null || 0 => 'Open news',
                1 => 'Read the article',
                final n => 'Read all $n articles',
              }),
            ),
          ),
        ],
      ),
    );
  }

  static (String, List<SummaryLink>) _summary(CoinNews news) => switch (news) {
    CoinNews(takeState: TakeState.ready, take: final take?) => (take.summary, take.links),
    CoinNews(articles: [final newest, ...]) => (
      'Latest: ${newest.title} (${newest.source})',
      [SummaryLink(quote: newest.title, url: newest.url)],
    ),
    _ => ('No news about ${news.name} in the last few days.', const <SummaryLink>[]),
  };
}
