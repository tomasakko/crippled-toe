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

/// Retries forever, waiting 0, 1, 2, 4 ... seconds, at most 30.
class _KeepRetrying implements IRetryPolicy {
  static const _maxDelayMs = 30000;

  @override
  int? nextRetryDelayInMilliseconds(RetryContext retryContext) =>
      retryContext.previousRetryCount == 0
      ? 0
      : math.min(_maxDelayMs, 1000 * math.pow(2, retryContext.previousRetryCount - 1).toInt());
}
