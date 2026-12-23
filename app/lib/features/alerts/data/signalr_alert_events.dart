import 'dart:async';

import '../../../core/api/price_hub.dart';
import '../domain/price_alert.dart';
import 'api_alerts_repository.dart';

/// Alerts as they fire, from the price hub's `AlertTriggered` message. Desktop
/// has no FCM, so this is how an open app hears about them.
Stream<PriceAlert> watchFiredAlerts(Uri baseUrl, {String? token}) {
  final hub = buildPriceHub(baseUrl, token: token);
  var isCancelled = false;
  late final StreamController<PriceAlert> controller;
  controller = StreamController<PriceAlert>(
    onListen: () async {
      hub.on('AlertTriggered', (arguments) {
        final alert = arguments?.firstOrNull;
        if (alert is Map<String, dynamic>) controller.add(parsePriceAlert(alert));
      });
      await openPriceHub(hub, isCancelled: () => isCancelled);
    },
    onCancel: () {
      isCancelled = true;
      return hub.stop();
    },
  );
  return controller.stream;
}
