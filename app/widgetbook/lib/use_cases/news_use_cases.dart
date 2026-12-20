import 'package:crippled_toe/core/api/backend_client.dart';
import 'package:crippled_toe/core/theme/coin_colors.dart';
import 'package:crippled_toe/features/news/data/sample_news.dart';
import 'package:crippled_toe/features/news/domain/coin_news.dart';
import 'package:crippled_toe/features/news/presentation/coin_news_sheet.dart';
import 'package:crippled_toe/features/news/presentation/news_providers.dart';
import 'package:crippled_toe/features/news/presentation/widgets/news_digest.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:crippled_toe/features/picks/data/sample_picks.dart';
import 'package:crippled_toe/features/picks/presentation/picks_providers.dart';
import 'package:material_ui/material_ui.dart';
import 'package:suite_ui/suite_ui.dart';
import 'package:widgetbook/widgetbook.dart' as wb;

/// The states the news sheet can be in.
enum _NewsState {
  ready('AI take ready'),
  notConfigured('No Anthropic key'),
  takeFailed('AI take failed'),
  noNews('No articles'),
  backendDown('Backend not running');

  const _NewsState(this.label);
  final String label;
}

class _NewsForState implements NewsRepository {
  const _NewsForState(this.state);

  final _NewsState state;

  @override
  Future<CoinNews> fetchCoinNews(String symbol) async {
    final now = DateTime.now();
    return switch (state) {
      _NewsState.ready => SampleNews.forCoin(symbol, 3, now),
      _NewsState.notConfigured => SampleNews.forCoin(
        symbol,
        3,
        now,
        takeState: TakeState.notConfigured,
      ),
      _NewsState.takeFailed => SampleNews.forCoin(symbol, 3, now, takeState: TakeState.error),
      _NewsState.noNews => SampleNews.forCoin(symbol, 0, now),
      _NewsState.backendDown => throw const BackendUnavailableException(
        "Can't reach the backend at http://localhost:5080.",
        hint: 'Start it with `dotnet run --project backend/src/CrippledToe.Api`.',
      ),
    };
  }
}

final newsFolder = wb.WidgetbookFolder(
  name: 'News',
  children: [
    wb.WidgetbookComponent(
      name: 'CoinNewsSheet',
      useCases: [
        wb.WidgetbookUseCase(
          name: 'All states',
          builder: (context) {
            final state = context.knobs.object.dropdown<_NewsState>(
              label: 'State',
              options: _NewsState.values,
              labelBuilder: (s) => s.label,
            );
            return ProviderScope(
              key: ValueKey(state),
              overrides: [
                newsRepositoryProvider.overrideWithValue(_NewsForState(state)),
                picksRepositoryProvider.overrideWithValue(SamplePicksRepository()),
              ],
              child: Align(
                alignment: Alignment.centerRight,
                child: SizedBox(
                  width: Tokens.sizeSidePanel,
                  child: ColoredBox(
                    color: SuiteColors.of(context).surfaceSolid,
                    child: CoinNewsSheet(
                      symbol: 'SOL',
                      name: 'Solana',
                      color: coinColorsFor(['SOL']).single,
                      holdingText: 'You hold €499.80',
                    ),
                  ),
                ),
              ),
            );
          },
        ),
      ],
    ),
    wb.WidgetbookComponent(
      name: 'NewsDigest',
      useCases: [
        wb.WidgetbookUseCase(
          name: 'All states',
          builder: (context) {
            final state = context.knobs.object.dropdown<_NewsState>(
              label: 'State',
              options: _NewsState.values,
              labelBuilder: (s) => s.label,
            );
            const symbols = ['BTC', 'ETH', 'KAS'];
            final colors = coinColorsFor(symbols);
            return ProviderScope(
              key: ValueKey(state),
              overrides: [newsRepositoryProvider.overrideWithValue(_NewsForState(state))],
              child: SingleChildScrollView(
                padding: const EdgeInsets.all(Tokens.space55),
                child: NewsDigest(
                  coins: [
                    for (final (i, symbol) in symbols.indexed)
                      (symbol: symbol, name: symbol, color: colors[i]),
                  ],
                  onOpen: (_) {},
                ),
              ),
            );
          },
        ),
      ],
    ),
  ],
);
