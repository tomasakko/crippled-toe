import '../domain/price_alert.dart';

/// Alerts kept in memory, for demo mode and Widgetbook.
class SampleAlertsRepository implements AlertsRepository {
  SampleAlertsRepository({List<PriceAlert>? alerts}) : _alerts = [...alerts ?? sampleAlerts];

  final List<PriceAlert> _alerts;
  var _nextId = 100;

  static final sampleAlerts = [
    PriceAlert(
      id: '1',
      symbol: 'SOL',
      direction: AlertDirection.above,
      targetEur: 160,
      isEnabled: true,
      createdAt: DateTime(2026, 12, 18),
    ),
    PriceAlert(
      id: '2',
      symbol: 'BTC',
      direction: AlertDirection.below,
      targetEur: 78000,
      isEnabled: true,
      createdAt: DateTime(2026, 12, 17),
    ),
    PriceAlert(
      id: '3',
      symbol: 'ETH',
      direction: AlertDirection.above,
      targetEur: 3400,
      isEnabled: true,
      createdAt: DateTime(2026, 12, 16),
    ),
    PriceAlert(
      id: '4',
      symbol: 'ADA',
      direction: AlertDirection.below,
      targetEur: 0.42,
      isEnabled: false,
      createdAt: DateTime(2026, 12, 10),
      triggeredAt: DateTime(2026, 12, 18, 14, 5),
      triggeredPriceEur: 0.419,
    ),
  ];

  @override
  Future<List<PriceAlert>> fetchAlerts() async => List.unmodifiable(_alerts);

  @override
  Future<PriceAlert> createAlert({
    required String symbol,
    required AlertDirection direction,
    required double targetEur,
  }) async {
    final alert = PriceAlert(
      id: '${_nextId++}',
      symbol: symbol,
      direction: direction,
      targetEur: targetEur,
      isEnabled: true,
      createdAt: DateTime.now(),
    );
    _alerts.insert(0, alert);
    return alert;
  }

  @override
  Future<PriceAlert> switchAlert(String id, {required bool isEnabled}) async {
    final index = _alerts.indexWhere((a) => a.id == id);
    final updated = _alerts[index].switched(isEnabled: isEnabled);
    _alerts[index] = updated;
    return updated;
  }

  @override
  Future<void> deleteAlert(String id) async => _alerts.removeWhere((a) => a.id == id);
}
