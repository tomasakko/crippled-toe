import 'dart:convert';

import '../../../core/api/backend_client.dart';
import '../domain/price_alert.dart';

/// Price alerts through `/api/alerts`.
class ApiAlertsRepository implements AlertsRepository {
  ApiAlertsRepository(this._backend);

  final BackendClient _backend;

  static const _path = '/api/alerts';

  @override
  Future<List<PriceAlert>> fetchAlerts() async => [
    for (final json in await _backend.getJsonList(_path))
      parsePriceAlert(json as Map<String, dynamic>),
  ];

  @override
  Future<PriceAlert> createAlert({
    required String symbol,
    required AlertDirection direction,
    required double targetEur,
  }) async {
    final response = await _backend.postJson(_path, {
      'symbol': symbol,
      'direction': direction.name,
      'targetEur': targetEur,
    });
    if (response.statusCode == 201) return parsePriceAlert(_decode(response.bodyBytes));
    throw AlertRequestException(
      BackendClient.problemDetail(response) ??
          "The backend didn't save the alert (HTTP ${response.statusCode}).",
    );
  }

  @override
  Future<PriceAlert> switchAlert(String id, {required bool isEnabled}) async {
    final response = await _backend.putJson('$_path/${Uri.encodeComponent(id)}', {
      'enabled': isEnabled,
    });
    if (response.statusCode == 200) return parsePriceAlert(_decode(response.bodyBytes));
    throw AlertRequestException(
      BackendClient.problemDetail(response) ??
          "Couldn't switch the alert (HTTP ${response.statusCode}).",
    );
  }

  @override
  Future<void> deleteAlert(String id) async {
    final response = await _backend.delete('$_path/${Uri.encodeComponent(id)}');
    if (response.statusCode case 204 || 404) return;
    throw AlertRequestException("Couldn't delete the alert (HTTP ${response.statusCode}).");
  }

  static Map<String, dynamic> _decode(List<int> body) =>
      jsonDecode(utf8.decode(body)) as Map<String, dynamic>;
}

/// Turns the backend's JSON (backend `PriceAlert`, also sent over the price hub) into a [PriceAlert].
PriceAlert parsePriceAlert(Map<String, dynamic> json) => PriceAlert(
  id: json['id'] as String,
  symbol: json['symbol'] as String,
  direction: json['direction'] == 'below' ? AlertDirection.below : AlertDirection.above,
  targetEur: (json['targetEur'] as num).toDouble(),
  isEnabled: json['enabled'] as bool,
  createdAt: DateTime.parse(json['createdAt'] as String),
  triggeredAt: switch (json['triggeredAt']) {
    final String at => DateTime.parse(at),
    _ => null,
  },
  triggeredPriceEur: (json['triggeredPriceEur'] as num?)?.toDouble(),
);
