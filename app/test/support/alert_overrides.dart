import 'package:crippled_toe/features/alerts/data/sample_alerts.dart';
import 'package:crippled_toe/features/alerts/domain/price_alert.dart';
import 'package:crippled_toe/features/alerts/domain/push_status.dart';
import 'package:crippled_toe/features/alerts/presentation/alerts_providers.dart';
import 'package:flutter_riverpod/misc.dart';

/// Alerts without a backend: in-memory alerts, no hub, no push.
List<Override> alertOverrides({AlertsRepository? repository, Stream<PriceAlert>? fired}) => [
  alertsRepositoryProvider.overrideWithValue(repository ?? SampleAlertsRepository()),
  firedAlertsProvider.overrideWith((ref) => fired ?? const Stream.empty()),
  pushRegistrationProvider.overrideWith((ref) async => PushStatus.unavailable),
];
