import 'dart:typed_data';

import 'package:http/http.dart' as http;

import '../../../core/api/backend_client.dart';
import '../domain/holding.dart';
import '../domain/portfolio_repository.dart';
import '../domain/price_history.dart';
import '../domain/trade_year.dart';
import '../domain/wallet_address.dart';

/// Reads `GET /api/portfolio` from the backend, which holds the exchange keys.
class ApiPortfolioRepository implements PortfolioRepository {
  ApiPortfolioRepository(this._backend);

  final BackendClient _backend;

  @override
  Future<Portfolio> fetchPortfolio() async {
    final json = await _backend.getJson('/api/portfolio');
    try {
      return parsePortfolio(json);
    } on Object {
      throw const BackendUnavailableException("The backend sent an answer the app can't read.");
    }
  }

  @override
  Future<PriceHistory> fetchPriceHistory(List<String> symbols, HistoryRange range) async {
    final query = Uri(queryParameters: {'symbols': symbols.join(','), 'range': range.label}).query;
    final json = await _backend.getJson('/api/prices/history?$query');
    try {
      return parsePriceHistory(json);
    } on Object {
      throw const BackendUnavailableException("The backend sent an answer the app can't read.");
    }
  }

  @override
  Future<List<PricePoint>> fetchWalletHistory() async =>
      parseWalletHistory(await _backend.getJson('/api/portfolio/history'));

  @override
  Future<TradeYear> fetchTradeYear(int year) async {
    final json = await _backend.getJson(_yearPath(year), timeout: _yearTimeout);
    try {
      return parseTradeYear(json);
    } on Object {
      throw const BackendUnavailableException("The backend sent an answer the app can't read.");
    }
  }

  @override
  Future<Uint8List> exportTradeYear(int year) =>
      _backend.getBytes('${_yearPath(year)}/export', timeout: _yearTimeout);

  /// Coinbase answers per coin, so a year can take a while.
  static const _yearTimeout = Duration(seconds: 90);

  static String _yearPath(int year) => '/api/portfolio/years/$year';

  @override
  Future<void> connectExchange(
    String exchangeId, {
    required String apiKey,
    required String apiSecret,
  }) async {
    _requireDone(
      await _backend.putJson(_credentialsPath(exchangeId), {
        'apiKey': apiKey,
        'apiSecret': apiSecret,
      }),
    );
  }

  @override
  Future<void> disconnectExchange(String exchangeId) async =>
      _requireDone(await _backend.delete(_credentialsPath(exchangeId)));

  @override
  Future<List<WalletAddress>> fetchWalletAddresses() async => [
    for (final json in (await _backend.getJsonList(_walletsPath)).cast<Map<String, dynamic>>())
      WalletAddress(
        id: json['id'] as String,
        symbol: json['symbol'] as String,
        address: json['address'] as String,
        name: json['name'] as String? ?? '',
        amount: (json['amount'] as num?)?.toDouble(),
      ),
  ];

  @override
  Future<void> addWalletAddress(String address, {String name = ''}) async =>
      _requireDone(await _backend.postJson(_walletsPath, {'address': address, 'name': name}));

  @override
  Future<void> removeWalletAddress(String id) async =>
      _requireDone(await _backend.delete('$_walletsPath/${Uri.encodeComponent(id)}'));

  static const _walletsPath = '/api/wallets';

  static String _credentialsPath(String exchangeId) =>
      '/api/exchanges/${Uri.encodeComponent(exchangeId)}/credentials';

  static void _requireDone(http.Response response) {
    if (response.statusCode == 204 || response.statusCode == 201) return;
    throw ExchangeConnectException(
      BackendClient.problemDetail(response) ??
          'The backend refused this (HTTP ${response.statusCode}).',
    );
  }
}

/// Turns the backend's JSON (see backend `PortfolioSnapshot`) into a [Portfolio].
Portfolio parsePortfolio(Map<String, dynamic> json) {
  double? number(Object? v) => (v as num?)?.toDouble();
  DateTime? time(Object? v) => v == null ? null : DateTime.parse(v as String);

  return Portfolio(
    cashEur: number(json['cashEur']) ?? 0,
    updatedAt: time(json['updatedAt']),
    warnings: [for (final w in (json['warnings'] as List<dynamic>? ?? const [])) w as String],
    holdings: [
      for (final h in (json['holdings'] as List<dynamic>? ?? const []).cast<Map<String, dynamic>>())
        Holding(
          symbol: h['symbol'] as String,
          name: h['name'] as String? ?? h['symbol'] as String,
          amount: number(h['amount']) ?? 0,
          staked: number(h['staked']) ?? 0,
          priceEur: number(h['priceEur']),
          change1dPercent: number(h['change1DPercent']),
          change1wPercent: number(h['change1WPercent']),
          change1yPercent: number(h['change1YPercent']),
        ),
    ],
    exchanges: [
      for (final e
          in (json['exchanges'] as List<dynamic>? ?? const []).cast<Map<String, dynamic>>())
        ExchangeStatus(
          id: e['id'] as String,
          name: e['name'] as String? ?? e['id'] as String,
          state: switch (e['state']) {
            'connected' => ExchangeState.connected,
            'error' => ExchangeState.error,
            _ => ExchangeState.notConfigured,
          },
          syncedAt: time(e['syncedAt']),
          message: e['message'] as String?,
        ),
    ],
  );
}

/// Turns `GET /api/portfolio/history` (see backend `WalletHistoryView`) into points.
List<PricePoint> parseWalletHistory(Map<String, dynamic> json) => [
  for (final day in (json['days'] as List<dynamic>).cast<Map<String, dynamic>>())
    PricePoint(DateTime.parse(day['readAt'] as String), (day['totalEur'] as num).toDouble()),
];

/// Turns `GET /api/portfolio/years/{year}` (see backend `YearView`) into a [TradeYear].
TradeYear parseTradeYear(Map<String, dynamic> json) {
  double number(Object? v) => (v as num).toDouble();
  double? optionalNumber(Object? v) => (v as num?)?.toDouble();
  Iterable<Map<String, dynamic>> items(String key) =>
      (json[key] as List<dynamic>).cast<Map<String, dynamic>>();

  return TradeYear(
    year: json['year'] as int,
    spentEur: number(json['spentEur']),
    receivedEur: number(json['receivedEur']),
    feesEur: number(json['feesEur']),
    warnings: (json['warnings'] as List<dynamic>).cast<String>(),
    coins: [
      for (final coin in items('coins'))
        CoinTotals(
          symbol: coin['symbol'] as String,
          boughtAmount: number(coin['boughtAmount']),
          spentEur: number(coin['spentEur']),
          soldAmount: number(coin['soldAmount']),
          receivedEur: number(coin['receivedEur']),
          averageBuyPriceEur: optionalNumber(coin['averageBuyPriceEur']),
        ),
    ],
    trades: [
      for (final trade in items('trades'))
        Trade(
          isBuy: trade['side'] == 'buy',
          symbol: trade['symbol'] as String,
          amount: number(trade['amount']),
          totalEur: number(trade['totalEur']),
          at: DateTime.parse(trade['at'] as String),
          exchange: trade['exchange'] as String,
        ),
    ],
  );
}

/// Turns `GET /api/prices/history` (see backend `PriceHistoryView`) into a [PriceHistory].
PriceHistory parsePriceHistory(Map<String, dynamic> json) => {
  for (final MapEntry(:key, :value) in (json['coins'] as Map<String, dynamic>).entries)
    key: [
      for (final p in (value as List<dynamic>).cast<Map<String, dynamic>>())
        PricePoint(DateTime.parse(p['time'] as String), (p['priceEur'] as num).toDouble()),
    ],
};
