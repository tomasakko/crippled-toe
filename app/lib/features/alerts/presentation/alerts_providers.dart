import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../../../core/api/backend_providers.dart';
import '../../../core/async/collect_latest.dart';
import '../../../core/config/app_config.dart';
import '../../portfolio/domain/live_prices.dart';
import '../../portfolio/presentation/portfolio_providers.dart';
import '../data/api_alerts_repository.dart';
import '../data/push_registration.dart';
import '../data/sample_alerts.dart';
import '../data/signalr_alert_events.dart';
import '../data/web_push/web_push.dart';
import '../domain/price_alert.dart';
import '../domain/push_status.dart';

/// The backend in normal runs, samples in demo mode. Tests and Widgetbook override it.
final alertsRepositoryProvider = Provider<AlertsRepository>((ref) {
  if (AppConfig.demoData) return SampleAlertsRepository();
  return ApiAlertsRepository(ref.watch(backendClientProvider));
});

/// Every alert, newest first, kept in step with what the user changes.
final alertsProvider = AsyncNotifierProvider<AlertsNotifier, List<PriceAlert>>(AlertsNotifier.new);

class AlertsNotifier extends AsyncNotifier<List<PriceAlert>> {
  AlertsRepository get _repository => ref.read(alertsRepositoryProvider);

  @override
  Future<List<PriceAlert>> build() => ref.watch(alertsRepositoryProvider).fetchAlerts();

  /// Throws [AlertRequestException] when the backend refuses it.
  Future<void> create({
    required String symbol,
    required AlertDirection direction,
    required double targetEur,
  }) async {
    final alert = await _repository.createAlert(
      symbol: symbol,
      direction: direction,
      targetEur: targetEur,
    );
    state = AsyncData([alert, ...?state.value]);
  }

  Future<void> setEnabled(String id, {required bool isEnabled}) async {
    final updated = await _repository.switchAlert(id, isEnabled: isEnabled);
    _replace(updated);
  }

  Future<void> delete(String id) async {
    await _repository.deleteAlert(id);
    state = AsyncData([...?state.value?.where((a) => a.id != id)]);
  }

  /// An alert fired on the backend; show it as triggered without a refetch.
  /// Not loaded yet: the first load brings it in already fired.
  void markFired(PriceAlert fired) {
    if (state.value == null) return;
    _replace(fired);
  }

  void _replace(PriceAlert alert) {
    state = AsyncData([
      for (final a in state.value ?? const <PriceAlert>[]) a.id == alert.id ? alert : a,
    ]);
  }
}

/// Alerts as they fire while the app is open. Silent in demo mode.
final firedAlertsProvider = StreamProvider<PriceAlert>((ref) {
  if (AppConfig.demoData) return const Stream.empty();
  final backend = ref.watch(backendSettingsProvider);
  return watchFiredAlerts(backend.baseUrl, token: backend.token);
});

/// The browser's push; tests swap it.
final webPushProvider = Provider<WebPush>((ref) => WebPush());

/// Registers for push once per app start and login.
final pushRegistrationProvider = FutureProvider<PushStatus>((ref) async {
  if (AppConfig.demoData) return PushStatus.unavailable;
  try {
    return await registerForPush(ref.watch(backendClientProvider), ref.watch(webPushProvider));
  } on Object {
    return PushStatus.unavailable;
  }
});

/// Coins offered in the new-alert form: the big five, then the rest of the user's coins.
const defaultAlertCoins = ['BTC', 'ETH', 'SOL', 'ADA', 'XRP'];

final alertCoinChoicesProvider = Provider<List<String>>((ref) {
  final held = ref.watch(
    portfolioProvider.select((p) => _joined(p.value?.holdings.map((h) => h.symbol))),
  );
  return {...defaultAlertCoins, ..._split(held)}.toList();
});

/// The coins to price, sorted and joined, so the live stream restarts only when the set changes.
final _pricedSymbolsProvider = Provider<String>((ref) {
  final alerted = ref.watch(
    alertsProvider.select((a) => _joined(a.value?.map((alert) => alert.symbol))),
  );
  return _joined(
    {..._split(alerted), ...ref.watch(alertCoinChoicesProvider)}.take(maxWatchedCoins),
  )!;
});

Iterable<String> _split(String? joined) => (joined ?? '').split(',').where((s) => s.isNotEmpty);

String? _joined(Iterable<String>? symbols) =>
    symbols == null ? null : ({...symbols}.toList()..sort()).join(',');

/// Live prices for every coin on the alerts screen, so rows and the form show "Now €...".
final alertPricesProvider = StreamProvider<Map<String, PriceTick>>((ref) {
  final symbols = _split(ref.watch(_pricedSymbolsProvider)).toSet();
  return collectLatest(
    ref.watch(livePriceSourceProvider).watch(symbols),
    keyOf: (tick) => tick.symbol,
    window: livePriceRefresh,
  );
}, retry: (_, _) => null);
