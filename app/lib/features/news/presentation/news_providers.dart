import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:url_launcher/url_launcher.dart';

import '../../../core/api/backend_providers.dart';
import '../../../core/config/app_config.dart';
import '../data/api_news_repository.dart';
import '../data/sample_news.dart';
import '../domain/coin_news.dart';

/// The backend in normal runs, samples in demo mode. Tests and Widgetbook override it.
final newsRepositoryProvider = Provider<NewsRepository>((ref) {
  if (AppConfig.demoData) return SampleNewsRepository();
  return ApiNewsRepository(ref.watch(backendClientProvider));
});

/// One coin's news; read fresh each time the sheet opens (the backend caches it).
/// No automatic retry: a first read can take a while, so the sheet offers "Try again" instead.
final coinNewsProvider = FutureProvider.autoDispose.family<CoinNews, String>(
  (ref, symbol) => ref.watch(newsRepositoryProvider).fetchCoinNews(symbol),
  retry: (_, _) => null,
);

/// Opens an article outside the app. Tests swap it to record the link.
final openLinkProvider = Provider<Future<bool> Function(Uri url)>(
  (ref) =>
      (url) => launchUrl(url, mode: LaunchMode.externalApplication),
);
