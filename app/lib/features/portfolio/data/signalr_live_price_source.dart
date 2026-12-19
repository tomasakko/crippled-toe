import 'dart:async';
import 'dart:math' as math;

import 'package:signalr_netcore/iretry_policy.dart';
import 'package:signalr_netcore/signalr_client.dart';

import '../domain/live_prices.dart';

/// Live prices from the backend's SignalR hub (`/hubs/prices`): calls
/// `Watch(symbols)`, then receives `PriceChanged` for every update.
class SignalRLivePriceSource implements LivePriceSource {
  SignalRLivePriceSource({required this.baseUrl});

  final Uri baseUrl;

  static const hubPath = '/hubs/prices';

  @override
  Stream<PriceTick> watch(Set<String> symbols) {
    late final StreamController<PriceTick> controller;
    final hub = HubConnectionBuilder()
        .withUrl(baseUrl.resolve(hubPath).toString())
        .withAutomaticReconnect(reconnectPolicy: _KeepRetrying())
        .build();

    Future<void> sendWatchList() async {
      final latest = await hub.invoke('Watch', args: [symbols.toList()]);
      for (final tick in (latest as List<Object?>?) ?? const []) {
        controller.add(parsePriceTick(tick! as Map<String, dynamic>));
      }
    }

    void fail(Object error) => controller.addError(
      LivePricesUnavailableException("Live prices aren't coming in ($error)."),
    );

    controller = StreamController<PriceTick>(
      onListen: () async {
        hub.on('PriceChanged', (arguments) {
          final tick = arguments?.firstOrNull;
          if (tick is Map<String, dynamic>) controller.add(parsePriceTick(tick));
        });
        // A reconnect gets a new connection id, so the server forgot what we watch.
        hub.onreconnected(({connectionId}) => sendWatchList().catchError(fail));
        hub.onclose(({error}) {
          if (error != null && !controller.isClosed) fail(error);
        });
        try {
          await hub.start();
          await sendWatchList();
        } on Object catch (error) {
          fail(error);
        }
      },
      onCancel: hub.stop,
    );
    return controller.stream;
  }
}

/// Turns the hub's JSON (backend `PriceTick`) into a [PriceTick].
PriceTick parsePriceTick(Map<String, dynamic> json) => PriceTick(
  symbol: json['symbol'] as String,
  priceEur: (json['priceEur'] as num).toDouble(),
  change1dPercent: (json['change1DPercent'] as num?)?.toDouble(),
  at: DateTime.parse(json['at'] as String),
);

/// Retries forever, waiting 0, 1, 2, 4 ... seconds, at most 30.
class _KeepRetrying implements IRetryPolicy {
  static const _maxDelayMs = 30000;

  @override
  int? nextRetryDelayInMilliseconds(RetryContext retryContext) =>
      retryContext.previousRetryCount == 0
      ? 0
      : math.min(_maxDelayMs, 1000 * math.pow(2, retryContext.previousRetryCount - 1).toInt());
}
