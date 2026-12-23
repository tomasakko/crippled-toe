import 'dart:async';
import 'dart:math' as math;

import 'package:crippled_toe/core/async/collect_latest.dart';
import 'package:crippled_toe/features/portfolio/data/sample_portfolios.dart';
import 'package:crippled_toe/features/portfolio/data/signalr_live_price_source.dart';
import 'package:crippled_toe/features/portfolio/data/simulated_live_price_source.dart';
import 'package:crippled_toe/features/portfolio/domain/holding.dart';
import 'package:crippled_toe/features/portfolio/domain/live_prices.dart';
import 'package:crippled_toe/features/portfolio/presentation/portfolio_providers.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';

import '../../support/fake_live_prices.dart';

PriceTick tick(String symbol, double price, {double? change1d}) =>
    PriceTick(symbol: symbol, priceEur: price, change1dPercent: change1d, at: DateTime.utc(2026));

void main() {
  const btc = Holding(
    symbol: 'BTC',
    name: 'Bitcoin',
    amount: 0.5,
    priceEur: 110,
    change1dPercent: 10,
    change1wPercent: 10,
    change1yPercent: -50,
  );

  group('withLivePrice', () {
    test('uses the live 1D change and measures 1W and 1Y again from their start price', () {
      final live = btc.withLivePrice(tick('BTC', 121, change1d: 2));

      expect(live.priceEur, 121);
      expect(live.valueEur, 60.5);
      expect(live.change1dPercent, 2);
      expect(live.change1wPercent, closeTo(21, 1e-9)); // started at 100
      expect(live.change1yPercent, closeTo(-45, 1e-9)); // started at 220
    });

    test('without a live 1D change, 1D is measured again too', () {
      expect(btc.withLivePrice(tick('BTC', 121)).change1dPercent, closeTo(21, 1e-9));
    });

    test('portfolio keeps its order and only changes coins with a live price', () {
      final portfolio = SamplePortfolios.full.withLivePrices({'ETH': tick('ETH', 1)});

      expect(
        portfolio.holdings.map((h) => h.symbol),
        SamplePortfolios.full.holdings.map((h) => h.symbol),
      );
      expect(portfolio.holdings[1].priceEur, 1);
      expect(portfolio.holdings[0], SamplePortfolios.full.holdings[0]);
      expect(portfolio.cashEur, SamplePortfolios.full.cashEur);
    });
  });

  test('once the line has dropped, a price older than the fetched one is skipped', () {
    final fetchedAt = SamplePortfolios.full.updatedAt!;
    PriceTick eth(Duration age) =>
        PriceTick(symbol: 'ETH', priceEur: 1, at: fetchedAt.subtract(age));
    double? ethPrice(PriceTick tick, {required bool isLive}) => SamplePortfolios.full
        .withLivePrices({'ETH': tick}, isLive: isLive)
        .holdings
        .firstWhere((h) => h.symbol == 'ETH')
        .priceEur;

    expect(ethPrice(eth(const Duration(minutes: 5)), isLive: false), isNot(1));
    expect(ethPrice(eth(const Duration(minutes: -5)), isLive: false), 1);
    expect(ethPrice(eth(const Duration(minutes: 5)), isLive: true), 1);
  });

  test('watches the 50 biggest coins at most, the backend limit', () async {
    final live = FakeLivePriceSource();
    final container = ProviderContainer(
      overrides: [
        portfolioRepositoryProvider.overrideWithValue(
          SamplePortfolioRepository(
            Portfolio(
              holdings: [
                for (var i = 0; i < 60; i++)
                  Holding(symbol: 'C$i', name: 'Coin $i', amount: 1, priceEur: 100.0 - i),
              ],
            ),
          ),
        ),
        livePriceSourceProvider.overrideWithValue(live),
      ],
    );
    addTearDown(container.dispose);
    container.listen(livePricesProvider, (_, _) {});
    await container.read(portfolioProvider.future);
    await Future<void>.delayed(Duration.zero);

    expect(live.watched, {for (var i = 0; i < maxWatchedCoins; i++) 'C$i'});
  });

  test('collectLatest passes the values before an error on before the error', () async {
    final events = <Object>[];
    final source = StreamController<PriceTick>();
    final subscription = collectLatest(
      source.stream,
      keyOf: (PriceTick t) => t.symbol,
      window: const Duration(milliseconds: 20),
    ).listen((prices) => events.add(prices.keys.single), onError: events.add);

    source
      ..add(tick('BTC', 1))
      ..addError('dropped');
    await Future<void>.delayed(const Duration(milliseconds: 60));

    expect(events, ['BTC', 'dropped']);
    await subscription.cancel();
  });

  test('collectLatest emits one map per window with the newest value per key', () async {
    final source = StreamController<PriceTick>();
    final maps = <Map<String, PriceTick>>[];
    final subscription = collectLatest(
      source.stream,
      keyOf: (PriceTick t) => t.symbol,
      window: const Duration(milliseconds: 20),
    ).listen(maps.add);

    source
      ..add(tick('BTC', 1))
      ..add(tick('BTC', 2))
      ..add(tick('ETH', 3));
    await Future<void>.delayed(const Duration(milliseconds: 60));

    expect(maps, hasLength(1));
    expect(maps.single.map((k, v) => MapEntry(k, v.priceEur)), {'BTC': 2, 'ETH': 3});
    await subscription.cancel();
  });

  test('simulated prices move at most 0.3% per step and skip unknown coins', () async {
    final source = SimulatedLivePriceSource(
      startPrices: const {'BTC': 100},
      interval: const Duration(milliseconds: 1),
      random: math.Random(1),
    );

    final ticks = await source.watch({'BTC', 'NOPE'}).take(5).toList();

    expect(ticks.map((t) => t.symbol).toSet(), {'BTC'});
    var previous = 100.0;
    for (final t in ticks) {
      expect((t.priceEur / previous - 1).abs(), lessThanOrEqualTo(0.003 + 1e-12));
      previous = t.priceEur;
    }
  });

  test('parsePriceTick reads the hub JSON', () {
    final parsed = parsePriceTick({
      'symbol': 'BTC',
      'priceEur': 84000,
      'change1DPercent': 1.5,
      'at': '2026-12-19T12:00:00+00:00',
    });

    expect((parsed.symbol, parsed.priceEur, parsed.change1dPercent), ('BTC', 84000.0, 1.5));
    expect(parsed.at, DateTime.utc(2026, 12, 19, 12));
  });

  test('livePricesProvider watches the portfolio coins and collects their prices', () async {
    final live = FakeLivePriceSource();
    final container = ProviderContainer(
      overrides: [
        portfolioRepositoryProvider.overrideWithValue(SamplePortfolioRepository()),
        livePriceSourceProvider.overrideWithValue(live),
      ],
    );
    addTearDown(container.dispose);
    final updates = <Map<String, PriceTick>>[];
    container.listen(livePricesProvider, (_, next) {
      if (next.value case final prices? when prices.isNotEmpty) updates.add(prices);
    });
    await container.read(portfolioProvider.future);
    await Future<void>.delayed(Duration.zero);

    live.send('SOL', 150);
    await Future<void>.delayed(livePriceRefresh * 2);

    expect(live.watched, contains('SOL'));
    expect(updates.last['SOL']?.priceEur, 150);
  });
}
