import 'dart:math' as math;

import 'package:signalr_netcore/iretry_policy.dart';
import 'package:signalr_netcore/signalr_client.dart';

/// The backend's SignalR hub for live prices and fired alerts.
const priceHubPath = '/hubs/prices';

/// A connection to the price hub that reconnects by itself; call `start()` to open it.
/// The [token] goes along as the hub's access token (a query parameter on WebSockets).
HubConnection buildPriceHub(Uri baseUrl, {String? token}) => HubConnectionBuilder()
    .withUrl(
      baseUrl.resolve(priceHubPath).toString(),
      options: HttpConnectionOptions(accessTokenFactory: token == null ? null : () async => token),
    )
    .withAutomaticReconnect(reconnectPolicy: _KeepRetrying())
    .build();

/// Opens [hub], trying again until it works or [isCancelled]; true when open.
/// The hub reconnects by itself only after a first connection. [onFailed] hears every failure.
Future<bool> openPriceHub(
  HubConnection hub, {
  required bool Function() isCancelled,
  void Function(Object error)? onFailed,
}) async {
  for (
    var delaySeconds = 1;
    !isCancelled();
    delaySeconds = math.min(delaySeconds * 2, _maxDelaySeconds)
  ) {
    try {
      await hub.start();
      return true;
    } on Object catch (error) {
      if (!isCancelled()) onFailed?.call(error);
      await Future<void>.delayed(Duration(seconds: delaySeconds));
    }
  }
  return false;
}

const _maxDelaySeconds = 30;

/// Retries forever, waiting 0, 1, 2, 4 ... seconds, at most 30.
class _KeepRetrying implements IRetryPolicy {
  @override
  int? nextRetryDelayInMilliseconds(RetryContext retryContext) =>
      retryContext.previousRetryCount == 0
      ? 0
      : 1000 * math.min(_maxDelaySeconds, math.pow(2, retryContext.previousRetryCount - 1).toInt());
}
