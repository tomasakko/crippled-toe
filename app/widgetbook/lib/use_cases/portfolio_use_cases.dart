import 'package:crippled_toe/core/api/backend_client.dart';
import 'package:crippled_toe/core/theme/coin_colors.dart';
import 'package:crippled_toe/features/portfolio/data/sample_portfolios.dart';
import 'package:crippled_toe/features/portfolio/data/simulated_live_price_source.dart';
import 'package:crippled_toe/features/portfolio/domain/holding.dart';
import 'package:crippled_toe/features/portfolio/domain/live_prices.dart';
import 'package:crippled_toe/features/portfolio/domain/portfolio_repository.dart';
import 'package:crippled_toe/features/portfolio/domain/price_history.dart';
import 'package:crippled_toe/features/portfolio/presentation/portfolio_providers.dart';
import 'package:crippled_toe/features/portfolio/presentation/portfolio_screen.dart';
import 'package:crippled_toe/features/portfolio/presentation/trade_year_sheet.dart';
import 'package:crippled_toe/features/portfolio/presentation/widgets/add_wallet_panel.dart';
import 'package:crippled_toe/features/portfolio/presentation/widgets/allocation_panel.dart';
import 'package:crippled_toe/features/portfolio/presentation/widgets/coin_row.dart';
import 'package:crippled_toe/features/portfolio/presentation/widgets/connect_exchange_panel.dart';
import 'package:crippled_toe/features/portfolio/presentation/widgets/empty_wallet_panel.dart';
import 'package:crippled_toe/features/portfolio/domain/exchange_setup.dart';
import 'package:crippled_toe/features/portfolio/presentation/widgets/period_toggle.dart';
import 'package:crippled_toe/features/portfolio/presentation/widgets/pnl_headline.dart';
import 'package:crippled_toe/features/portfolio/presentation/widgets/price_chart.dart';
import 'package:crippled_toe/features/portfolio/presentation/widgets/sync_status.dart';
import 'package:crippled_toe/features/portfolio/presentation/widgets/wallet_history_panel.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:material_ui/material_ui.dart';
import 'package:widgetbook/widgetbook.dart' as wb;
import 'package:suite_ui/suite_ui.dart';

/// The states the portfolio screen can be in, for the screen use case.
enum _ScreenState {
  holdings('Holdings'),
  empty('Connected, empty account'),
  cashOnly('Cash only'),
  notConfigured('No API key yet'),
  keyRejected('Key rejected'),
  backendDown('Backend not running');

  const _ScreenState(this.label);
  final String label;

  SamplePortfolioRepository get repository => switch (this) {
    holdings => SamplePortfolioRepository(SamplePortfolios.full),
    empty => SamplePortfolioRepository(SamplePortfolios.empty),
    cashOnly => SamplePortfolioRepository(SamplePortfolios.cashOnly),
    notConfigured => SamplePortfolioRepository(SamplePortfolios.notConfigured),
    keyRejected => SamplePortfolioRepository(SamplePortfolios.keyRejected),
    backendDown => SamplePortfolioRepository(
      null,
      const BackendUnavailableException(
        "Can't reach the backend at http://localhost:5080.",
        hint:
            'Start it with `dotnet run --project backend/src/CrippledToe.Api`, '
            'then pull down to refresh.',
      ),
    ),
  };
}

/// Components sit at the top at phone width, like in the app, and scroll
/// when they are taller than the preview.
Widget _padded(Widget child) => SingleChildScrollView(
  padding: const EdgeInsets.all(Tokens.space55),
  child: Center(
    child: ConstrainedBox(constraints: const BoxConstraints(maxWidth: 430), child: child),
  ),
);

ChangePeriod _periodKnob(BuildContext context) => context.knobs.object.segmented<ChangePeriod>(
  label: 'Period',
  options: ChangePeriod.values,
  labelBuilder: (p) => p.label,
);

final _simulatedPrices = SimulatedLivePriceSource(
  startPrices: {for (final holding in SamplePortfolios.holdings) holding.symbol: ?holding.priceEur},
);

class _NoLivePrices implements LivePriceSource {
  const _NoLivePrices();

  @override
  Stream<PriceTick> watch(Set<String> symbols) => const Stream.empty();
}

final portfolioFolder = wb.WidgetbookFolder(
  name: 'Portfolio',
  children: [
    wb.WidgetbookComponent(
      name: 'PortfolioScreen',
      useCases: [
        wb.WidgetbookUseCase(
          name: 'All states',
          builder: (context) {
            final state = context.knobs.object.dropdown<_ScreenState>(
              label: 'State',
              options: _ScreenState.values,
              labelBuilder: (s) => s.label,
            );
            final isLive = context.knobs.boolean(
              label: 'Simulated live prices',
              initialValue: true,
            );
            return ProviderScope(
              key: ValueKey((state, isLive)),
              overrides: [
                portfolioRepositoryProvider.overrideWithValue(state.repository),
                livePriceSourceProvider.overrideWithValue(
                  isLive ? _simulatedPrices : const _NoLivePrices(),
                ),
              ],
              child: const PortfolioScreen(),
            );
          },
        ),
      ],
    ),
    wb.WidgetbookComponent(
      name: 'PnlHeadline',
      useCases: [
        wb.WidgetbookUseCase(
          name: 'Default',
          builder: (context) {
            final eur = context.knobs.double.input(label: 'P&L (€)', initialValue: 48.12);
            final pct = context.knobs.double.input(label: 'P&L (%)', initialValue: 1.32);
            final noHistory = context.knobs.boolean(label: 'No price history');
            return _padded(
              PnlHeadline(
                period: _periodKnob(context),
                change: noHistory ? null : PeriodChange(eur: eur, percent: pct),
              ),
            );
          },
        ),
      ],
    ),
    wb.WidgetbookComponent(
      name: 'PeriodToggle',
      useCases: [
        wb.WidgetbookUseCase(
          name: 'Default',
          builder: (context) => _padded(const _TogglePlayground()),
        ),
      ],
    ),
    wb.WidgetbookComponent(
      name: 'AllocationPanel',
      useCases: [
        wb.WidgetbookUseCase(
          name: 'Sample portfolio',
          builder: (context) {
            final p = SamplePortfolios.full;
            final colors = coinColorsFor(p.holdings.map((h) => h.symbol));
            return _padded(
              AllocationPanel(
                totalEur: p.totalEur,
                slices: [
                  for (final (i, h) in p.holdings.indexed)
                    AllocationSlice(label: h.symbol, share: p.shareOf(h), color: colors[i]),
                  AllocationSlice(
                    label: 'EUR',
                    share: p.cashShare,
                    color: Tokens.colorNeonCyan.withValues(alpha: 0.35),
                  ),
                ],
              ),
            );
          },
        ),
        wb.WidgetbookUseCase(
          name: 'One coin',
          builder: (context) => _padded(
            const AllocationPanel(
              totalEur: 25,
              slices: [AllocationSlice(label: 'BTC', share: 1, color: Tokens.colorCoinBtc)],
            ),
          ),
        ),
      ],
    ),
    wb.WidgetbookComponent(
      name: 'CoinRow',
      useCases: [
        wb.WidgetbookUseCase(
          name: 'Sample coins',
          builder: (context) {
            final period = _periodKnob(context);
            final holdings = SamplePortfolios.holdings;
            final colors = coinColorsFor(holdings.map((h) => h.symbol));
            return _padded(
              Column(
                mainAxisSize: MainAxisSize.min,
                children: [
                  for (final (i, h) in holdings.indexed) ...[
                    CoinRow(
                      holding: h,
                      color: colors[i],
                      period: period,
                      history: SamplePortfolios.history(h, period.historyRange, _chartEnd),
                      onOpenChart: () {},
                    ),
                    const SizedBox(height: Tokens.space3),
                  ],
                  const CashRow(cashEur: 42.5),
                ],
              ),
            );
          },
        ),
        wb.WidgetbookUseCase(
          name: 'No euro price',
          builder: (context) => _padded(
            const CoinRow(
              holding: Holding(symbol: 'NOPE', name: 'NOPE', amount: 5, priceEur: null),
              color: Tokens.colorChartSeries1,
              period: ChangePeriod.day,
            ),
          ),
        ),
      ],
    ),
    wb.WidgetbookComponent(
      name: 'PriceChart',
      useCases: [
        for (final range in HistoryRange.values)
          wb.WidgetbookUseCase(
            name: 'Bitcoin ${range.label}',
            builder: (context) => _padded(
              PriceChart(
                points: SamplePortfolios.history(SamplePortfolios.holdings.first, range, _chartEnd),
                color: coinColorsFor(const ['BTC']).single,
                range: range,
              ),
            ),
          ),
      ],
    ),
    wb.WidgetbookComponent(
      name: 'WalletHistoryPanel',
      useCases: [
        wb.WidgetbookUseCase(
          name: 'Three weeks with missing days',
          builder: (context) =>
              _padded(WalletHistoryPanel(points: SamplePortfolios.walletHistory(_chartEnd))),
        ),
        wb.WidgetbookUseCase(
          name: 'First day',
          builder: (context) => _padded(
            WalletHistoryPanel(points: SamplePortfolios.walletHistory(_chartEnd).take(1).toList()),
          ),
        ),
      ],
    ),
    wb.WidgetbookComponent(
      name: 'TradeYearSheet',
      useCases: [
        wb.WidgetbookUseCase(
          name: 'A year with trades',
          builder: (context) => ProviderScope(
            overrides: [portfolioRepositoryProvider.overrideWithValue(SamplePortfolioRepository())],
            child: const TradeYearSheet(),
          ),
        ),
      ],
    ),
    wb.WidgetbookComponent(
      name: 'SyncStatus',
      useCases: [
        wb.WidgetbookUseCase(
          name: 'All states',
          builder: (context) {
            final now = DateTime.now();
            return _padded(
              Column(
                mainAxisSize: MainAxisSize.min,
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  for (final e in [
                    ExchangeStatus(
                      id: 'bitvavo',
                      name: 'Bitvavo',
                      state: ExchangeState.connected,
                      syncedAt: now.subtract(const Duration(minutes: 2)),
                    ),
                    const ExchangeStatus(
                      id: 'bitvavo',
                      name: 'Bitvavo',
                      state: ExchangeState.error,
                    ),
                    const ExchangeStatus(
                      id: 'bitvavo',
                      name: 'Bitvavo',
                      state: ExchangeState.notConfigured,
                    ),
                  ]) ...[SyncStatus(exchange: e, now: now), const SizedBox(height: Tokens.space4)],
                ],
              ),
            );
          },
        ),
      ],
    ),
    wb.WidgetbookComponent(
      name: 'Message panels',
      useCases: [
        wb.WidgetbookUseCase(
          name: 'Empty wallet',
          builder: (context) => _padded(
            EmptyWalletPanel(
              cashEur: context.knobs.double.input(label: 'Cash (€)', initialValue: 0),
              onFindStart: () {},
            ),
          ),
        ),
        wb.WidgetbookUseCase(
          name: 'Add your own wallet',
          builder: (context) => _padded(
            AddWalletPanel(
              // Type "bad" as the address to see a refused one.
              onAdd: (address, _) async {
                if (address == 'bad') {
                  throw const ExchangeConnectException('This is not an address.');
                }
              },
            ),
          ),
        ),
        for (final exchange in ExchangeSetup.all)
          wb.WidgetbookUseCase(
            name: 'Connect ${exchange.name}',
            builder: (context) => _padded(
              ConnectExchangePanel(
                exchange: exchange,
                // Type "bad" as the key to see a refused key.
                onConnect: (apiKey, _) async {
                  await Future<void>.delayed(const Duration(milliseconds: 600));
                  if (apiKey == 'bad') {
                    throw ExchangeConnectException('${exchange.name} refused this key.');
                  }
                },
              ),
            ),
          ),
      ],
    ),
  ],
);

class _TogglePlayground extends StatefulWidget {
  const _TogglePlayground();

  @override
  State<_TogglePlayground> createState() => _TogglePlaygroundState();
}

class _TogglePlaygroundState extends State<_TogglePlayground> {
  ChangePeriod _period = ChangePeriod.day;

  @override
  Widget build(BuildContext context) =>
      PeriodToggle(selected: _period, onChanged: (p) => setState(() => _period = p));
}

/// Fixed, so the sample charts look the same on every run.
final _chartEnd = DateTime.utc(2026, 12, 18, 12);
