import '../../../core/api/backend_client.dart';
import '../domain/holding.dart';
import '../domain/portfolio_repository.dart';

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
  Future<void> connectExchange(
    String exchangeId, {
    required String apiKey,
    required String apiSecret,
  }) async {
    final response = await _backend.putJson(
      '/api/exchanges/${Uri.encodeComponent(exchangeId)}/credentials',
      {'apiKey': apiKey, 'apiSecret': apiSecret},
    );
    if (response.statusCode == 204) return;
    throw ExchangeConnectException(
      BackendClient.problemDetail(response) ??
          'The backend refused the key (HTTP ${response.statusCode}).',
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
