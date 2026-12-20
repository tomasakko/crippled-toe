import 'package:flutter/foundation.dart';

enum AlertDirection { above, below }

/// "Tell me when [symbol] goes above/below [targetEur]". Fires once and then
/// switches itself off; switching it on again re-arms it.
@immutable
class PriceAlert {
  const PriceAlert({
    required this.id,
    required this.symbol,
    required this.direction,
    required this.targetEur,
    required this.isEnabled,
    required this.createdAt,
    this.triggeredAt,
    this.triggeredPriceEur,
  });

  final String id;
  final String symbol;
  final AlertDirection direction;
  final double targetEur;
  final bool isEnabled;
  final DateTime createdAt;
  final DateTime? triggeredAt;
  final double? triggeredPriceEur;

  bool get hasTriggered => triggeredAt != null;

  /// This alert switched on (re-armed, forgetting when it fired) or off, as the backend does it.
  PriceAlert switched({required bool isEnabled}) => PriceAlert(
    id: id,
    symbol: symbol,
    direction: direction,
    targetEur: targetEur,
    isEnabled: isEnabled,
    createdAt: createdAt,
    triggeredAt: isEnabled ? null : triggeredAt,
    triggeredPriceEur: isEnabled ? null : triggeredPriceEur,
  );
}

/// The user's price alerts, kept by the backend (which also watches prices and sends push).
abstract interface class AlertsRepository {
  Future<List<PriceAlert>> fetchAlerts();

  /// Throws [AlertRequestException] with a readable reason when the backend refuses it.
  Future<PriceAlert> createAlert({
    required String symbol,
    required AlertDirection direction,
    required double targetEur,
  });

  Future<PriceAlert> switchAlert(String id, {required bool isEnabled});

  Future<void> deleteAlert(String id);
}

/// The backend refused an alert; [message] says why, for the user.
class AlertRequestException implements Exception {
  const AlertRequestException(this.message);

  final String message;

  @override
  String toString() => message;
}
