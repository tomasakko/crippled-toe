import 'package:flutter/foundation.dart';

import 'live_prices.dart';

/// The periods the portfolio can show change and profit & loss for.
enum ChangePeriod {
  day('1D', 'today', '24h change'),
  week('1W', 'this week', '7d change'),
  year('1Y', 'this year', '1y change');

  const ChangePeriod(this.label, this.headlineLabel, this.columnLabel);

  /// Toggle label, e.g. `1D`.
  final String label;

  /// Used after "Profit & loss ·", e.g. `today`.
  final String headlineLabel;

  /// Header above the coin list's change column, e.g. `24h change`.
  final String columnLabel;
}

/// One coin the user holds (summed over all exchanges), valued in euros.
@immutable
class Holding {
  const Holding({
    required this.symbol,
    required this.name,
    required this.amount,
    required this.priceEur,
    this.staked = 0,
    this.change1dPercent,
    this.change1wPercent,
    this.change1yPercent,
  });

  /// Ticker, e.g. `BTC`.
  final String symbol;
  final String name;

  /// Units held, staked ones included.
  final double amount;

  /// Units locked in staking (part of [amount]).
  final double staked;

  /// Latest euro price; null when the coin has no euro market.
  final double? priceEur;

  /// Price change in percent (−3.2 means −3.2%), null when unknown.
  final double? change1dPercent;
  final double? change1wPercent;
  final double? change1yPercent;

  bool get hasPrice => priceEur != null;

  /// Value in euros, or null when there's no price.
  double? get valueEur => priceEur == null ? null : amount * priceEur!;

  double? changePercent(ChangePeriod period) => switch (period) {
    ChangePeriod.day => change1dPercent,
    ChangePeriod.week => change1wPercent,
    ChangePeriod.year => change1yPercent,
  };

  /// This holding at a live price. Period changes are measured again from the
  /// same starting price, so 1W and 1Y move with the live price too.
  Holding withLivePrice(PriceTick tick) {
    final oldPrice = priceEur;
    double? measureAgain(double? percent) {
      if (oldPrice == null || percent == null || percent <= -100) return null;
      final startPrice = oldPrice / (1 + percent / 100);
      return (tick.priceEur / startPrice - 1) * 100;
    }

    return Holding(
      symbol: symbol,
      name: name,
      amount: amount,
      staked: staked,
      priceEur: tick.priceEur,
      change1dPercent: tick.change1dPercent ?? measureAgain(change1dPercent),
      change1wPercent: measureAgain(change1wPercent),
      change1yPercent: measureAgain(change1yPercent),
    );
  }

  @override
  bool operator ==(Object other) =>
      other is Holding &&
      other.symbol == symbol &&
      other.name == name &&
      other.amount == amount &&
      other.staked == staked &&
      other.priceEur == priceEur &&
      other.change1dPercent == change1dPercent &&
      other.change1wPercent == change1wPercent &&
      other.change1yPercent == change1yPercent;

  @override
  int get hashCode => Object.hash(
    symbol,
    name,
    amount,
    staked,
    priceEur,
    change1dPercent,
    change1wPercent,
    change1yPercent,
  );
}

/// How the value of what you hold now moved over a period. Buys and sells
/// during the period are not counted (only current balances are read).
@immutable
class PeriodChange {
  const PeriodChange({required this.eur, required this.percent});

  final double eur;
  final double percent;

  bool get isGain => eur >= 0;
}

enum ExchangeState { notConfigured, connected, error }

/// Whether an exchange is set up and how its last sync went.
@immutable
class ExchangeStatus {
  const ExchangeStatus({
    required this.id,
    required this.name,
    required this.state,
    this.syncedAt,
    this.message,
  });

  /// e.g. `bitvavo`.
  final String id;
  final String name;
  final ExchangeState state;

  /// The user's own addresses on one network, not an exchange.
  bool get isWallet => id.startsWith('wallet-');
  final DateTime? syncedAt;

  /// What went wrong, written for the user. Only set when [state] is error.
  final String? message;
}

/// All holdings plus cash, the exchanges they come from, and derived totals.
@immutable
class Portfolio {
  const Portfolio({
    required this.holdings,
    this.cashEur = 0,
    this.exchanges = const [],
    this.warnings = const [],
    this.updatedAt,
  });

  /// Biggest value first; coins without a price last.
  final List<Holding> holdings;

  /// Euros in the accounts, not invested.
  final double cashEur;
  final List<ExchangeStatus> exchanges;

  /// Partial problems to show, e.g. prices missing.
  final List<String> warnings;
  final DateTime? updatedAt;

  /// Value of all priced coins.
  double get coinsEur => holdings.fold(0, (sum, h) => sum + (h.valueEur ?? 0));

  /// Coins plus cash.
  double get totalEur => coinsEur + cashEur;

  /// No coins and no cash.
  bool get isEmpty => holdings.isEmpty && cashEur == 0;

  bool get anyConnected => exchanges.any((e) => e.state == ExchangeState.connected);

  /// True when no exchange has been set up yet.
  bool get noneConfigured =>
      exchanges.isEmpty || exchanges.every((e) => e.state == ExchangeState.notConfigured);

  List<ExchangeStatus> get failing =>
      exchanges.where((e) => e.state == ExchangeState.error).toList();

  /// Changes with a buy, a sale or a deposit, not with prices.
  String get walletKey =>
      [for (final h in holdings) '${h.symbol}=${h.amount}', 'EUR=$cashEur'].join(',');

  /// The same portfolio with live prices applied, in the same order (rows
  /// shouldn't jump around while prices move). Once the line has dropped
  /// ([isLive] false), a price older than this portfolio's own is skipped.
  Portfolio withLivePrices(Map<String, PriceTick> livePrices, {bool isLive = true}) {
    if (livePrices.isEmpty) return this;
    bool isUsable(PriceTick tick) => isLive || updatedAt == null || tick.at.isAfter(updatedAt!);
    return Portfolio(
      holdings: [
        for (final holding in holdings)
          if (livePrices[holding.symbol] case final tick? when isUsable(tick))
            holding.withLivePrice(tick)
          else
            holding,
      ],
      cashEur: cashEur,
      exchanges: exchanges,
      warnings: warnings,
      updatedAt: updatedAt,
    );
  }

  /// Share of the total (coins plus cash) per holding, 0..1. Empty portfolio: 0.
  double shareOf(Holding holding) => totalEur == 0 ? 0 : (holding.valueEur ?? 0) / totalEur;

  double get cashShare => totalEur == 0 ? 0 : cashEur / totalEur;

  /// Profit & loss of the coins held now over [period], from each coin's
  /// price change. Null when no coin has a change for that period.
  PeriodChange? change(ChangePeriod period) {
    var now = 0.0;
    var then = 0.0;
    for (final h in holdings) {
      final value = h.valueEur;
      final pct = h.changePercent(period);
      if (value == null || pct == null || pct <= -100) continue;
      now += value;
      then += value / (1 + pct / 100);
    }
    if (then == 0) return null;
    return PeriodChange(eur: now - then, percent: (now - then) / then * 100);
  }
}
