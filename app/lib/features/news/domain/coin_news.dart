/// How the news reads for a coin overall.
enum Sentiment { positive, mixed, negative }

/// Why there is or isn't a take on a coin's news.
enum TakeState {
  ready,

  /// No Anthropic key on the backend.
  notConfigured,
  noNews,
  error,
}

/// Where two articles tell a different story. [articleNumbers] are 1-based
/// positions in [CoinNews.articles].
class Disagreement {
  const Disagreement({required this.point, this.articleNumbers = const []});

  final String point;
  final List<int> articleNumbers;
}

/// The LLM's short read of a coin's recent news.
class CoinTake {
  const CoinTake({
    required this.summary,
    required this.sentiment,
    this.disagreements = const [],
    required this.model,
    required this.madeAt,
  });

  final String summary;
  final Sentiment sentiment;
  final List<Disagreement> disagreements;
  final String model;
  final DateTime madeAt;
}

class NewsArticle {
  const NewsArticle({
    required this.title,
    required this.url,
    required this.source,
    required this.publishedAt,
  });

  final String title;
  final Uri url;
  final String source;
  final DateTime publishedAt;
}

/// A coin's recent articles, newest first, and the take on them.
class CoinNews {
  const CoinNews({
    required this.symbol,
    required this.name,
    required this.fetchedAt,
    required this.articles,
    required this.takeState,
    this.take,
    this.takeError,
  });

  final String symbol;
  final String name;
  final DateTime fetchedAt;
  final List<NewsArticle> articles;
  final TakeState takeState;
  final CoinTake? take;

  /// Why the take failed, for the user, when [takeState] is [TakeState.error].
  final String? takeError;
}

/// Where coin news comes from: the backend, or samples in demo mode.
abstract interface class NewsRepository {
  /// Throws `BackendUnavailableException` when the backend can't be used.
  Future<CoinNews> fetchCoinNews(String symbol);
}
