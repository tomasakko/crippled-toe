import 'dart:async';

import '../../../core/api/price_hub.dart';
import '../domain/live_prices.dart';

/// Live prices from the backend's SignalR hub (`/hubs/prices`): calls
/// `Watch(symbols)`, then receives `PriceChanged` for every update.
class SignalRLivePriceSource implements LivePriceSource {
  SignalRLivePriceSource({required this.baseUrl, this.token});

  final Uri baseUrl;
  final String? token;

  @override
  Stream<PriceTick> watch(Set<String> symbols) {
    late final StreamController<PriceTick> controller;
    var isCancelled = false;
    final hub = buildPriceHub(baseUrl, token: token);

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
        hub.onreconnecting(({error}) => fail(error ?? 'reconnecting'));
        try {
          if (await openPriceHub(hub, isCancelled: () => isCancelled, onFailed: fail)) {
            await sendWatchList();
          }
        } on Object catch (error) {
          fail(error);
        }
      },
      onCancel: () {
        isCancelled = true;
        return hub.stop();
      },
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
