import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';
import 'package:suite_ui/suite_ui.dart';

import '../../../core/format/money.dart';
import '../../../core/layout/page_list_view.dart';
import '../../../core/router/app_router.dart';
import '../../../core/theme/coin_colors.dart';
import '../../../core/widgets/load_error_panel.dart';
import '../../../core/widgets/max_rows_list.dart';
import '../../../core/widgets/section_heading.dart';
import '../../news/presentation/coin_news_sheet.dart';
import '../../news/presentation/widgets/news_digest.dart';
import '../../picks/presentation/picks_providers.dart';
import '../domain/exchange_setup.dart';
import '../domain/holding.dart';
import '../domain/price_history.dart';
import 'portfolio_providers.dart';
import 'price_chart_sheet.dart';
import 'trade_year_sheet.dart';
import 'widgets/add_wallet_panel.dart';
import 'widgets/allocation_panel.dart';
import 'widgets/coin_row.dart';
import 'widgets/connect_exchange_panel.dart';
import 'widgets/empty_wallet_panel.dart';
import 'widgets/period_toggle.dart';
import 'widgets/pnl_headline.dart';
import 'widgets/sync_status.dart';
import 'widgets/wallet_history_panel.dart';

/// The portfolio overview: P&L for 1D/1W/1Y, allocation donut and the coin
/// list, from every connected exchange via the backend. Also covers the
/// states before there's anything to show: no key yet, an empty account,
/// cash only, a rejected key and an unreachable backend.
class PortfolioScreen extends ConsumerWidget {
  const PortfolioScreen({super.key});

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final portfolio = ref.watch(portfolioProvider);
    Future<void> refresh() {
      ref.invalidate(priceHistoryProvider);
      ref.invalidate(walletHistoryProvider);
      return ref.refresh(portfolioProvider.future).then((_) {}, onError: (_) {});
    }

    final Widget body;
    if (portfolio.hasValue) {
      body = _LivePortfolioBody(fetched: portfolio.requireValue, onRefresh: refresh);
    } else if (portfolio.hasError) {
      body = _Centered(
        child: LoadErrorPanel(
          key: const Key('backend-unreachable'),
          title: "CAN'T LOAD YOUR PORTFOLIO",
          error: portfolio.error!,
          onRetry: refresh,
        ),
      );
    } else {
      body = const Center(child: CircularProgressIndicator());
    }

    return Scaffold(
      appBar: AppBar(
        title: const Text('PORTFOLIO'),
        actions: [
          IconButton(
            tooltip: 'Buys and sells',
            icon: const Icon(Icons.receipt_long_outlined),
            onPressed: () => showTradeYear(context),
          ),
          IconButton(
            tooltip: 'Refresh',
            icon: const Icon(Icons.refresh),
            onPressed: portfolio.isLoading ? null : refresh,
          ),
          const SizedBox(width: Tokens.space4),
        ],
        bottom: portfolio.isLoading && portfolio.hasValue
            ? const PreferredSize(
                preferredSize: Size.fromHeight(Tokens.sizeProgress),
                child: LinearProgressIndicator(minHeight: Tokens.sizeProgress),
              )
            : null,
      ),
      body: RefreshIndicator(onRefresh: refresh, child: body),
    );
  }
}

/// Applies live prices to the fetched portfolio; only this subtree rebuilds when they move.
class _LivePortfolioBody extends ConsumerWidget {
  const _LivePortfolioBody({required this.fetched, required this.onRefresh});

  final Portfolio fetched;
  final VoidCallback onRefresh;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final live = ref.watch(livePricesProvider);
    final livePrices = live.value ?? const {};
    final isLive = livePrices.isNotEmpty && !live.hasError;
    return _PortfolioBody(
      portfolio: fetched.withLivePrices(livePrices, isLive: isLive),
      isLive: isLive,
      onRefresh: onRefresh,
    );
  }
}

/// Coin rows shown before the list scrolls, and coins in the news digest.
const maxRowsShown = 6;

class _PortfolioBody extends ConsumerWidget {
  const _PortfolioBody({required this.portfolio, required this.isLive, required this.onRefresh});

  final Portfolio portfolio;

  /// Prices are streaming in, not only from the last refresh.
  final bool isLive;
  final VoidCallback onRefresh;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final text = Theme.of(context).textTheme;
    final period = ref.watch(changePeriodProvider);
    final failing = portfolio.failing;

    final status = [
      for (final exchange in portfolio.exchanges)
        if (portfolio.noneConfigured || exchange.state != ExchangeState.notConfigured)
          SyncStatus(exchange: exchange),
      if (isLive) const LiveBadge(),
    ];

    List<Widget> errorPanel(ExchangeStatus e) => [
      _ExchangeErrorPanel(exchange: e, onRetry: onRefresh),
      if (ExchangeSetup.find(e.id) case final setup?) ...[
        const SizedBox(height: Tokens.space6),
        ConnectExchangePanel(
          key: Key('replace-${e.id}-key'),
          exchange: setup,
          isReplacing: true,
          onConnect: ref.read(exchangeKeysProvider).connectTo(e.id),
        ),
      ],
    ];

    final List<Widget> content;
    if (portfolio.noneConfigured) {
      content = const [_FirstExchange()];
    } else if (portfolio.isEmpty && failing.isNotEmpty) {
      content = [for (final e in failing) ...errorPanel(e)];
    } else if (portfolio.holdings.isEmpty) {
      content = [
        if (portfolio.cashEur > 0) ...[
          Text('TOTAL VALUE', style: text.labelSmall),
          const SizedBox(height: Tokens.space2),
          Text(
            formatEur(portfolio.totalEur),
            key: const Key('portfolio-total'),
            style: text.displayMedium?.copyWith(
              fontFamily: Tokens.fontFamilyBody,
              fontWeight: Tokens.fontWeightBold,
              shadows: const [Tokens.textShadowGlowHero],
            ),
          ),
          const SizedBox(height: Tokens.space7),
        ],
        EmptyWalletPanel(
          cashEur: portfolio.cashEur,
          onFindStart: ref.watch(recommendationsEnabledProvider)
              ? () => GoRouter.maybeOf(context)?.go(AppRoutes.picks)
              : null,
        ),
      ];
    } else {
      content = _holdingsContent(context, ref, period);
    }

    return PageListView(
      // Always scrollable, so pull-to-refresh works on short content too.
      physics: const AlwaysScrollableScrollPhysics(),
      children: [
        Wrap(spacing: Tokens.space6, runSpacing: Tokens.space2, children: status),
        const SizedBox(height: Tokens.space6),
        for (final warning in portfolio.warnings) ...[
          SuiteNotice(text: warning),
          const SizedBox(height: Tokens.space4),
        ],
        if (!portfolio.isEmpty)
          for (final e in failing) ...[...errorPanel(e), const SizedBox(height: Tokens.space6)],
        ...content,
        const SizedBox(height: Tokens.space7),
      ],
    );
  }

  List<Widget> _holdingsContent(BuildContext context, WidgetRef ref, ChangePeriod period) {
    final colors = SuiteColors.of(context);
    final text = Theme.of(context).textTheme;
    final holdings = portfolio.holdings;
    final coinColors = coinColorsFor(holdings.map((h) => h.symbol));
    final history = ref.watch(rowPriceHistoryProvider);
    final now = DateTime.now();
    void openNews(Holding h, Color color) => showCoinNews(
      context,
      symbol: h.symbol,
      name: h.name,
      color: color,
      holdingText: h.valueEur == null ? null : 'You hold ${formatEur(h.valueEur!)}',
    );

    final headline = Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        PnlHeadline(period: period, change: portfolio.change(period)),
        const SizedBox(height: Tokens.space55),
        PeriodToggle(selected: period, onChanged: ref.read(changePeriodProvider.notifier).select),
      ],
    );
    final allocation = AllocationPanel(
      slices: _slices(holdings, coinColors, colors),
      totalEur: portfolio.totalEur,
    );

    return [
      LayoutBuilder(
        builder: (context, constraints) => constraints.maxWidth >= Tokens.breakpointSplit
            ? Row(
                crossAxisAlignment: CrossAxisAlignment.center,
                children: [
                  Expanded(child: headline),
                  const SizedBox(width: Tokens.space7),
                  SizedBox(width: Tokens.sizeSidePanel, child: allocation),
                ],
              )
            : Column(
                crossAxisAlignment: CrossAxisAlignment.stretch,
                children: [
                  headline,
                  const SizedBox(height: Tokens.space6),
                  allocation,
                ],
              ),
      ),
      const SizedBox(height: Tokens.space7),
      Row(
        crossAxisAlignment: CrossAxisAlignment.end,
        children: [
          const Expanded(child: SectionHeading('YOUR COINS')),
          Padding(
            // Lines up with the change column, left of each row's news button.
            padding: const EdgeInsets.only(
              right: Tokens.space5 + Tokens.sizeTouchTarget + Tokens.space5,
            ),
            child: Text(period.columnLabel.toUpperCase(), style: text.labelSmall),
          ),
        ],
      ),
      const SizedBox(height: Tokens.space4),
      MaxRowsList(
        maxVisible: maxRowsShown,
        children: [
          for (final (i, h) in holdings.indexed)
            CoinRow(
              key: Key('coin-${h.symbol}'),
              holding: h,
              color: coinColors[i],
              period: period,
              history: endingAtLivePrice(history[h.symbol] ?? const [], h.priceEur, now),
              onOpenChart: () => showPriceChart(
                context,
                holding: h,
                color: coinColors[i],
                range: period.historyRange,
              ),
              onOpenNews: () => openNews(h, coinColors[i]),
            ),
          if (portfolio.cashEur > 0) CashRow(cashEur: portfolio.cashEur),
        ],
      ),
      const SizedBox(height: Tokens.space7),
      if (ref.watch(walletHistoryProvider).value case final days? when days.isNotEmpty) ...[
        WalletHistoryPanel(
          // With an exchange down the total is too low, so the line stops at the last saved day.
          points: portfolio.failing.isEmpty
              ? endingAtLivePrice(days, portfolio.totalEur, now)
              : days,
        ),
        const SizedBox(height: Tokens.space7),
      ],
      NewsDigest(
        coins: [
          for (final (i, h) in holdings.take(maxRowsShown).indexed)
            (symbol: h.symbol, name: h.name, color: coinColors[i]),
        ],
        onOpen: (coin) => openNews(holdings.firstWhere((h) => h.symbol == coin.symbol), coin.color),
      ),
    ];
  }

  /// Up to five coins by value, the rest grouped as "Other", then cash.
  List<AllocationSlice> _slices(
    List<Holding> holdings,
    List<Color> coinColors,
    SuiteColors colors,
  ) {
    const maxCoins = 5;
    final priced = [
      for (final (i, h) in holdings.indexed)
        if (h.valueEur != null && h.valueEur! > 0) (h, coinColors[i]),
    ];
    final shown = priced.take(priced.length > maxCoins + 1 ? maxCoins : priced.length);
    final rest = priced
        .skip(shown.length)
        .fold(0.0, (sum, entry) => sum + portfolio.shareOf(entry.$1));
    return [
      for (final (h, color) in shown)
        AllocationSlice(label: h.symbol, share: portfolio.shareOf(h), color: color),
      if (rest > 0) AllocationSlice(label: 'Other', share: rest, color: Tokens.colorChartOther),
      if (portfolio.cashEur > 0)
        AllocationSlice(
          label: 'EUR',
          share: portfolio.cashShare,
          color: colors.accent.withValues(alpha: Tokens.opacityGlow),
        ),
    ];
  }
}

/// Nothing is connected yet: pick an exchange and enter its key, or follow an address.
class _FirstExchange extends ConsumerStatefulWidget {
  const _FirstExchange();

  @override
  ConsumerState<_FirstExchange> createState() => _FirstExchangeState();
}

class _FirstExchangeState extends ConsumerState<_FirstExchange> {
  /// Null means the user's own wallet.
  ExchangeSetup? _picked = ExchangeSetup.all.first;

  @override
  Widget build(BuildContext context) => Column(
    crossAxisAlignment: CrossAxisAlignment.stretch,
    children: [
      SuiteChoiceChips<ExchangeSetup?>(
        semanticLabel: 'Where your coins are',
        choices: [
          for (final setup in ExchangeSetup.all)
            SuiteChoice(value: setup, label: setup.name, key: Key('pick-${setup.id}')),
          const SuiteChoice(value: null, label: 'Own wallet', key: Key('pick-wallet')),
        ],
        selected: _picked,
        onChanged: (setup) => setState(() => _picked = setup),
      ),
      const SizedBox(height: Tokens.space5),
      if (_picked case final exchange?)
        ConnectExchangePanel(
          // A new form per exchange, so a typed key never goes to the other one.
          key: ValueKey(exchange.id),
          exchange: exchange,
          onConnect: ref.read(exchangeKeysProvider).connectTo(exchange.id),
        )
      else
        AddWalletPanel(onAdd: ref.read(walletChangesProvider).add),
    ],
  );
}

class _ExchangeErrorPanel extends StatelessWidget {
  const _ExchangeErrorPanel({required this.exchange, required this.onRetry});

  final ExchangeStatus exchange;
  final VoidCallback onRetry;

  @override
  Widget build(BuildContext context) => SuiteMessagePanel(
    key: Key('exchange-error-${exchange.id}'),
    icon: Icons.error_outline,
    iconColor: SuiteColors.of(context).warning,
    title: "${exchange.name.toUpperCase()} DIDN'T SYNC",
    body: exchange.message ?? 'Something went wrong reading your balance.',
    primaryLabel: 'Try again',
    onPrimary: onRetry,
  );
}

/// Keeps a lone panel readable on wide screens and scrollable for refresh.
class _Centered extends StatelessWidget {
  const _Centered({required this.child});

  final Widget child;

  @override
  Widget build(BuildContext context) => ListView(
    physics: const AlwaysScrollableScrollPhysics(),
    padding: const EdgeInsets.all(Tokens.space55),
    children: [
      Center(
        child: ConstrainedBox(
          constraints: const BoxConstraints(maxWidth: Tokens.sizePanelMax),
          child: child,
        ),
      ),
    ],
  );
}
