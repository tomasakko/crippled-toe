import '../domain/coin_news.dart';

/// Made-up news for demo mode (`--dart-define=DEMO_DATA=true`), tests and
/// Widgetbook. Every headline is marked as a sample.
class SampleNewsRepository implements NewsRepository {
  SampleNewsRepository({DateTime Function()? now}) : _now = now ?? DateTime.now;

  final DateTime Function() _now;

  /// Coins with this ticker get no articles, to show the empty state.
  static const quietSymbol = 'KAS';

  @override
  Future<CoinNews> fetchCoinNews(String symbol) async =>
      SampleNews.forCoin(symbol, symbol == quietSymbol ? 0 : 3, _now());
}

abstract final class SampleNews {
  static const _names = {
    'BTC': 'Bitcoin',
    'ETH': 'Ethereum',
    'SOL': 'Solana',
    'KAS': 'Kaspa',
    'XRP': 'XRP',
  };

  static CoinNews forCoin(
    String symbol,
    int articleCount,
    DateTime now, {
    TakeState takeState = TakeState.ready,
  }) {
    final name = _names[symbol] ?? symbol;
    final headlines = [
      ('Decrypt', 2, '[Sample] $name network activity climbs to a yearly high'),
      ('CoinDesk', 5, '[Sample] Big payment firm adds $name support'),
      ('Bloomberg.com', 9, '[Sample] Analysts say the $name rally may cool off'),
    ];
    final articles = [
      for (final (source, hoursAgo, title) in headlines.take(articleCount))
        NewsArticle(
          title: title,
          url: Uri.https('example.com', '/news/${symbol.toLowerCase()}/$hoursAgo'),
          source: source,
          publishedAt: now.subtract(Duration(hours: hoursAgo)),
        ),
    ];
    final hasTake = takeState == TakeState.ready && articles.isNotEmpty;
    return CoinNews(
      symbol: symbol,
      name: name,
      fetchedAt: now,
      articles: articles,
      takeState: articles.isEmpty ? TakeState.noNews : takeState,
      takeError: takeState == TakeState.error ? 'Claude could not be reached.' : null,
      take: hasTake
          ? CoinTake(
              summary:
                  'Sample take: most recent coverage of $name is upbeat, with more use of the '
                  'network and a new payment partner, but one analyst expects the rally to cool off.',
              sentiment: Sentiment.positive,
              links: [
                if (articles.isNotEmpty)
                  SummaryLink(quote: 'more use of the network', url: articles.first.url),
                if (articles.length > 1)
                  SummaryLink(quote: 'a new payment partner', url: articles[1].url),
                if (articles.length > 2)
                  SummaryLink(
                    quote: 'one analyst expects the rally to cool off',
                    url: articles[2].url,
                  ),
              ],
              upsides: [
                if (articles.isNotEmpty)
                  NewsPoint(
                    point: '$name network use is at a yearly high.',
                    url: articles.first.url,
                  ),
              ],
              downsides: [
                if (articles.length > 2)
                  NewsPoint(point: 'The rally may cool off.', url: articles[2].url),
              ],
              disagreements: const [
                Disagreement(
                  point:
                      'Article 1 sees growing use; article 3 warns the good news may be priced in.',
                  articleNumbers: [1, 3],
                ),
              ],
              model: 'sample',
              madeAt: now,
            )
          : null,
    );
  }
}
