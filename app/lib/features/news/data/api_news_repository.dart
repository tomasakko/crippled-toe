import '../../../core/api/backend_client.dart';
import '../domain/coin_news.dart';

/// Reads `GET /api/news/{symbol}`: the backend reads the feeds and asks the LLM.
class ApiNewsRepository implements NewsRepository {
  ApiNewsRepository(this._backend);

  final BackendClient _backend;

  /// A first read fetches every feed and waits for the LLM, so it may take a while.
  static const timeout = Duration(seconds: 90);

  @override
  Future<CoinNews> fetchCoinNews(String symbol) async {
    final json = await _backend.getJson(
      '/api/news/${Uri.encodeComponent(symbol)}',
      timeout: timeout,
    );
    try {
      return parseCoinNews(json);
    } on Object {
      throw const BackendUnavailableException("The backend sent news the app can't read.");
    }
  }
}

/// Turns the backend's JSON (see backend `CoinNews`) into [CoinNews].
CoinNews parseCoinNews(Map<String, dynamic> json) {
  List<Map<String, dynamic>> list(Object? v) =>
      (v as List<dynamic>? ?? const []).cast<Map<String, dynamic>>();
  final takeJson = json['take'] as Map<String, dynamic>? ?? const {};
  final take = takeJson['take'] as Map<String, dynamic>?;

  // Article numbers count every article the backend sent, also ones dropped below.
  final urls = [for (final a in list(json['articles'])) Uri.tryParse(a['url'] as String? ?? '')];
  Uri? articleUrl(Object? number) => switch (number) {
    final int n when n >= 1 && n <= urls.length => switch (urls[n - 1]) {
      final url? when isWebLink(url) => url,
      _ => null,
    },
    _ => null,
  };
  List<NewsPoint> points(Object? json) => [
    for (final p in list(json))
      NewsPoint(
        point: p['point'] as String,
        url: articleUrl((p['articleNumbers'] as List<dynamic>? ?? const []).firstOrNull),
      ),
  ];

  return CoinNews(
    symbol: json['symbol'] as String,
    name: json['name'] as String? ?? json['symbol'] as String,
    fetchedAt: DateTime.parse(json['fetchedAt'] as String),
    articles: [
      for (final a in list(json['articles']))
        if (Uri.tryParse(a['url'] as String? ?? '') case final url? when isWebLink(url))
          NewsArticle(
            title: a['title'] as String,
            url: url,
            source: a['source'] as String? ?? url.host,
            publishedAt: DateTime.parse(a['publishedAt'] as String),
          ),
    ],
    takeState: switch (takeJson['state']) {
      'ready' => TakeState.ready,
      'notConfigured' => TakeState.notConfigured,
      'noNews' => TakeState.noNews,
      _ => TakeState.error,
    },
    takeError: takeJson['error'] as String?,
    take: take == null
        ? null
        : CoinTake(
            summary: take['summary'] as String,
            sentiment: parseSentiment(take['sentiment']) ?? Sentiment.mixed,
            disagreements: [
              for (final d in list(take['disagreements']))
                Disagreement(
                  point: d['point'] as String,
                  articleNumbers: [
                    for (final n in d['articleNumbers'] as List<dynamic>? ?? const []) n as int,
                  ],
                ),
            ],
            model: take['model'] as String? ?? '',
            madeAt: DateTime.parse(take['madeAt'] as String),
            links: [
              for (final l in list(take['links']))
                if (articleUrl(l['articleNumber']) case final url?)
                  SummaryLink(quote: l['quote'] as String, url: url),
            ],
            upsides: points(take['upsides']),
            downsides: points(take['downsides']),
          ),
  );
}

/// Links from feeds are untrusted: only http(s) links may be opened.
bool isWebLink(Uri url) => url.isScheme('https') || url.isScheme('http');

/// The backend's camelCase sentiment, or null when there is none.
Sentiment? parseSentiment(Object? json) => switch (json) {
  'positive' => Sentiment.positive,
  'mixed' => Sentiment.mixed,
  'negative' => Sentiment.negative,
  _ => null,
};
