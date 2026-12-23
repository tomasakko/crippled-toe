import 'package:flutter/gestures.dart';

import 'dart:convert';

import 'package:crippled_toe/core/api/backend_client.dart';
import 'package:crippled_toe/features/news/data/api_news_repository.dart';
import 'package:crippled_toe/features/news/data/sample_news.dart';
import 'package:crippled_toe/features/news/domain/coin_news.dart';
import 'package:crippled_toe/features/news/presentation/news_providers.dart';
import 'package:crippled_toe/features/news/presentation/widgets/take_panel.dart';
import 'package:crippled_toe/features/portfolio/data/sample_portfolios.dart';
import 'package:crippled_toe/features/portfolio/presentation/portfolio_providers.dart';
import 'package:crippled_toe/features/portfolio/presentation/portfolio_screen.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';
import 'package:material_ui/material_ui.dart';
import 'package:suite_ui/suite_ui.dart';

import '../../support/pick_overrides.dart';
import '../../support/fake_live_prices.dart';

/// Answers every coin with [news], or throws [error].
class FakeNewsRepository implements NewsRepository {
  FakeNewsRepository({this.news, this.error});

  final CoinNews Function(String symbol)? news;
  final Object? error;
  final asked = <String>[];

  @override
  Future<CoinNews> fetchCoinNews(String symbol) async {
    asked.add(symbol);
    if (error case final error?) throw error;
    return news!(symbol);
  }
}

final _now = DateTime.now();

Future<List<Uri>> pumpAndOpenNews(
  WidgetTester tester,
  NewsRepository news, {
  Size size = const Size(390, 844),
  bool recommendations = true,
}) async {
  tester.view.physicalSize = size;
  tester.view.devicePixelRatio = 1;
  addTearDown(tester.view.reset);
  final opened = <Uri>[];
  await tester.pumpWidget(
    ProviderScope(
      overrides: [
        portfolioRepositoryProvider.overrideWithValue(
          SamplePortfolioRepository(SamplePortfolios.full),
        ),
        livePriceSourceProvider.overrideWithValue(FakeLivePriceSource()),
        newsRepositoryProvider.overrideWithValue(news),
        ...pickOverrides(recommendations: recommendations),
        openLinkProvider.overrideWithValue((url) async {
          opened.add(url);
          return true;
        }),
      ],
      child: MaterialApp(theme: SuiteTheme.cyber(), home: const PortfolioScreen()),
    ),
  );
  await tester.pumpAndSettle();
  await tester.tap(find.byKey(const Key('news-BTC')));
  await tester.pumpAndSettle();
  return opened;
}

void main() {
  group('parseCoinNews', () {
    Map<String, dynamic> backendJson() => {
      'symbol': 'BTC',
      'name': 'Bitcoin',
      'fetchedAt': '2026-12-19T15:00:00+00:00',
      'articles': [
        {
          'title': 'Bitcoin rallies',
          'url': 'https://example.com/a',
          'source': 'Decrypt',
          'publishedAt': '2026-12-19T13:00:00+00:00',
          'coins': ['BTC'],
          'foundVia': ['rss:Decrypt'],
        },
        {
          'title': 'Sneaky',
          'url': 'javascript:alert(1)',
          'source': 'Bad',
          'publishedAt': '2026-12-19T12:00:00+00:00',
        },
      ],
      'take': {
        'state': 'ready',
        'take': {
          'summary': 'Upbeat.',
          'sentiment': 'negative',
          'links': [
            {'quote': 'Upbeat', 'articleNumber': 1},
            {'quote': 'Sneaky', 'articleNumber': 2},
          ],
          'upsides': [
            {
              'point': 'Rally.',
              'articleNumbers': [1],
            },
          ],
          'downsides': [
            {
              'point': 'Bad link.',
              'articleNumbers': [2],
            },
          ],
          'disagreements': [
            {
              'point': 'A vs B',
              'articleNumbers': [1, 2],
            },
          ],
          'model': 'claude-haiku-5-5',
          'madeAt': '2026-12-19T15:00:01+00:00',
        },
        'error': null,
      },
    };

    test('reads articles and the take, and drops links that are not http(s)', () {
      final news = parseCoinNews(backendJson());

      expect(news.name, 'Bitcoin');
      expect(news.articles.single.url, Uri.parse('https://example.com/a'));
      expect(news.takeState, TakeState.ready);
      expect(news.take!.sentiment, Sentiment.negative);
      expect(news.take!.disagreements.single.articleNumbers, [1, 2]);
      // Article numbers count the dropped article too, and never link to it.
      expect(news.take!.links.single.url, Uri.parse('https://example.com/a'));
      expect(news.take!.upsides.single.url, Uri.parse('https://example.com/a'));
      expect(news.take!.downsides.single.url, isNull);
    });

    test('reads take states without a take', () {
      final json = backendJson()..['take'] = {'state': 'notConfigured'};
      expect(parseCoinNews(json).takeState, TakeState.notConfigured);
      expect(parseCoinNews(json).take, isNull);
    });

    test('ApiNewsRepository asks the backend for one coin', () async {
      Uri? asked;
      final repository = ApiNewsRepository(
        BackendClient(
          baseUrl: Uri.parse('http://localhost:5080'),
          client: MockClient((request) async {
            asked = request.url;
            return http.Response(jsonEncode(backendJson()), 200);
          }),
        ),
      );

      final news = await repository.fetchCoinNews('BTC');

      expect(asked.toString(), 'http://localhost:5080/api/news/BTC');
      expect(news.articles, hasLength(1));
    });

    test('a refused ticker becomes BackendUnavailableException with the reason', () async {
      final repository = ApiNewsRepository(
        BackendClient(
          baseUrl: Uri.parse('http://localhost:5080'),
          client: MockClient(
            (_) async => http.Response(jsonEncode({'detail': "'X!' is not a coin ticker."}), 400),
          ),
        ),
      );

      await expectLater(
        repository.fetchCoinNews('X!'),
        throwsA(
          isA<BackendUnavailableException>().having(
            (e) => e.message,
            'message',
            contains('ticker'),
          ),
        ),
      );
    });
  });

  testWidgets('the news button opens a sheet with the take and articles that open in the browser', (
    tester,
  ) async {
    final news = FakeNewsRepository(news: (symbol) => SampleNews.forCoin(symbol, 3, _now));
    final opened = await pumpAndOpenNews(tester, news);

    expect(news.asked.where((s) => s == 'BTC'), ['BTC']);
    expect(find.byType(BottomSheet), findsOneWidget);
    expect(find.text('BITCOIN NEWS'), findsOneWidget);
    expect(find.text('You hold €1,839.83 · 3 articles'), findsOneWidget);
    expect(find.text('▲ POSITIVE'), findsOneWidget);
    expect(find.textContaining('Sources disagree'), findsOneWidget);
    // The pick for this coin: already at its max inside the Starter rules.
    expect(find.byKey(const Key('suggested-amount')), findsOneWidget);
    expect(find.text('€0'), findsOneWidget);

    await tester.scrollUntilVisible(
      find.byKey(const Key('article-2')),
      200,
      scrollable: find.descendant(of: find.byType(BottomSheet), matching: find.byType(Scrollable)),
    );
    await tester.ensureVisible(find.byKey(const Key('article-2')));
    await tester.pumpAndSettle();
    await tester.tap(find.byKey(const Key('article-2')));
    expect(opened, [Uri.https('example.com', '/news/btc/5')]);

    await tester.tap(find.byTooltip('Close'));
    await tester.pumpAndSettle();
    expect(find.text('BITCOIN NEWS'), findsNothing);
  });

  testWidgets('information-only: the news sheet has the take but no euro amount', (tester) async {
    await pumpAndOpenNews(
      tester,
      FakeNewsRepository(news: (symbol) => SampleNews.forCoin(symbol, 3, _now)),
      recommendations: false,
    );

    expect(find.text('▲ POSITIVE'), findsOneWidget);
    expect(find.byKey(const Key('suggested-amount')), findsNothing);
  });

  testWidgets('claims in the take link to their article, with the good and bad news', (
    tester,
  ) async {
    final news = FakeNewsRepository(news: (symbol) => SampleNews.forCoin(symbol, 3, _now));
    final opened = await pumpAndOpenNews(tester, news);

    expect(find.text('▲ GOOD NEWS'), findsOneWidget);
    expect(find.text('▼ BAD NEWS'), findsOneWidget);
    final summary = find.byKey(const Key('take-summary'));
    final linked =
        tester.widget<RichText>(find.descendant(of: summary, matching: find.byType(RichText))).text
            as TextSpan;
    final spans = <TextSpan>[];
    linked.visitChildren((span) {
      if (span is TextSpan && span.recognizer != null) spans.add(span);
      return true;
    });
    expect(spans.map((s) => s.text), [
      'more use of the network',
      'a new payment partner',
      'one analyst expects the rally to cool off',
    ]);

    (spans[1].recognizer! as TapGestureRecognizer).onTap!();
    expect(opened, [Uri.https('example.com', '/news/btc/5')]);
  });

  testWidgets('on desktop the news opens as a side panel', (tester) async {
    await pumpAndOpenNews(
      tester,
      FakeNewsRepository(news: (symbol) => SampleNews.forCoin(symbol, 3, _now)),
      size: const Size(1440, 900),
    );

    expect(find.byType(BottomSheet), findsNothing);
    expect(find.text('BITCOIN NEWS'), findsOneWidget);
    expect(tester.getRect(find.byKey(const Key('take-panel'))).right, lessThanOrEqualTo(1440));
    expect(
      tester.getRect(find.byKey(const Key('take-panel'))).left,
      greaterThan(1440 - Tokens.sizeSidePanel),
    );
  });

  testWidgets('without an Anthropic key the sheet shows how to add one', (tester) async {
    await pumpAndOpenNews(
      tester,
      FakeNewsRepository(
        news: (symbol) => SampleNews.forCoin(symbol, 3, _now, takeState: TakeState.notConfigured),
      ),
    );

    expect(find.text(TakePanel.setKeyCommand), findsOneWidget);
    expect(find.byKey(const Key('sentiment')), findsNothing);
    expect(find.byKey(const Key('article-1')), findsOneWidget);
  });

  testWidgets('no articles says so', (tester) async {
    await pumpAndOpenNews(
      tester,
      FakeNewsRepository(news: (symbol) => SampleNews.forCoin(symbol, 0, _now)),
    );
    expect(find.textContaining('No articles about Bitcoin'), findsOneWidget);
  });

  testWidgets('a failed take keeps the articles', (tester) async {
    await pumpAndOpenNews(
      tester,
      FakeNewsRepository(
        news: (symbol) => SampleNews.forCoin(symbol, 3, _now, takeState: TakeState.error),
      ),
    );
    expect(find.text('No AI take right now: Claude could not be reached.'), findsOneWidget);
    expect(find.byKey(const Key('article-1')), findsOneWidget);
  });

  testWidgets('backend down shows a retry that asks again', (tester) async {
    final news = FakeNewsRepository(
      error: const BackendUnavailableException("Can't reach the backend."),
    );
    await pumpAndOpenNews(tester, news);

    expect(find.byKey(const Key('news-error')), findsOneWidget);
    await tester.tap(find.text('Try again'));
    await tester.pumpAndSettle();
    expect(news.asked.where((s) => s == 'BTC'), ['BTC', 'BTC']);
  });
}
