import 'dart:async';
import 'dart:math' as math;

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
      // The hub reconnects by itself only after a first connection, so keep trying until then.
      for (
        var delaySeconds = 1;
        !isCancelled;
        delaySeconds = math.min(delaySeconds * 2, _maxDelaySeconds)
      ) {
        try {
          await hub.start();
          return;
        } on Object {
          await Future<void>.delayed(Duration(seconds: delaySeconds));
        }
      }
    },
    onCancel: () {
      isCancelled = true;
      return hub.stop();
    },
  );
  return controller.stream;
}

const _maxDelaySeconds = 30;
