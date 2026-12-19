import 'dart:async';
import 'dart:convert';

import 'package:http/http.dart' as http;

import '../domain/holding.dart';
import '../domain/portfolio_repository.dart';

/// Reads `GET /api/portfolio` from the Crippled Toe backend, which holds the
/// exchange keys. The app itself never sees a key or secret.
class ApiPortfolioRepository implements PortfolioRepository {
  ApiPortfolioRepository({required this.baseUrl, http.Client? client})
    : _client = client ?? http.Client();

  final Uri baseUrl;
  final http.Client _client;

  static const timeout = Duration(seconds: 30);

  @override
  Future<Portfolio> fetchPortfolio() async {
    final response = await _send(
      () => _client.get(baseUrl.resolve('/api/portfolio'), headers: {'Accept': 'application/json'}),
    );
    if (response.statusCode != 200) {
      throw PortfolioUnavailableException(
        'The backend answered with an error (HTTP ${response.statusCode}).',
        hint: 'Check the backend console for details.',
      );
    }
    try {
      return parsePortfolio(jsonDecode(utf8.decode(response.bodyBytes)) as Map<String, dynamic>);
    } on Object {
      throw const PortfolioUnavailableException("The backend sent an answer the app can't read.");
    }
  }

  @override
  Future<void> connectExchange(
    String exchangeId, {
    required String apiKey,
    required String apiSecret,
  }) async {
    final response = await _send(
      () => _client.put(
        baseUrl.resolve('/api/exchanges/${Uri.encodeComponent(exchangeId)}/credentials'),
        headers: {'Content-Type': 'application/json'},
        body: jsonEncode({'apiKey': apiKey, 'apiSecret': apiSecret}),
      ),
    );
    if (response.statusCode == 204) return;
    throw ExchangeConnectException(
      _problemDetail(response) ?? 'The backend refused the key (HTTP ${response.statusCode}).',
    );
  }

  /// Runs a request, turning "backend not running" into [PortfolioUnavailableException].
  Future<http.Response> _send(Future<http.Response> Function() request) async {
    try {
      return await request().timeout(timeout);
    } on TimeoutException {
      throw PortfolioUnavailableException(
        'The backend at $baseUrl took too long to answer.',
        hint: 'Check that it is running, then try again.',
      );
    } on http.ClientException {
      throw PortfolioUnavailableException(
        "Can't reach the backend at $baseUrl.",
        hint:
            'Start it with `dotnet run --project backend/src/CrippledToe.Api`, '
            'then pull down to refresh.',
      );
    }
  }

  /// The `detail` of an RFC 7807 problem response, if there is one.
  static String? _problemDetail(http.Response response) {
    try {
      final json = jsonDecode(utf8.decode(response.bodyBytes)) as Map<String, dynamic>;
      return json['detail'] as String?;
    } on Object {
      return null;
    }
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
