import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../../../core/api/backend_providers.dart';
import '../../../core/config/app_config.dart';
import '../data/api_picks_repository.dart';
import '../data/sample_picks.dart';
import '../domain/money_rules.dart';
import '../domain/pick.dart';

/// The backend in normal runs, samples in demo mode. Tests and Widgetbook override it.
final picksRepositoryProvider = Provider<PicksRepository>((ref) {
  if (AppConfig.demoData) return SamplePicksRepository();
  return ApiPicksRepository(ref.watch(backendClientProvider));
});

/// The money rules and presets; saving them refreshes the picks.
final rulesProvider = AsyncNotifierProvider<RulesNotifier, RulesView>(RulesNotifier.new);

class RulesNotifier extends AsyncNotifier<RulesView> {
  @override
  Future<RulesView> build() => ref.watch(picksRepositoryProvider).fetchRules();

  /// Throws [RulesRequestException] when the backend refuses them.
  Future<void> save(MoneyRules rules) async {
    state = AsyncData(await ref.read(picksRepositoryProvider).saveRules(rules));
    ref.invalidate(picksProvider);
  }
}

final picksProvider = FutureProvider<PicksResult>(
  (ref) => ref.watch(picksRepositoryProvider).fetchPicks(),
);

final pickTrackRecordProvider = FutureProvider<PickTrackRecord>(
  (ref) => ref.watch(picksRepositoryProvider).fetchTrackRecord(),
);

/// The pick for one coin once picks are loaded, for the news sheet.
final pickForCoinProvider = Provider.family<Pick?, String>(
  (ref, symbol) => ref.watch(picksProvider.select((p) => p.value?.forCoin(symbol))),
);
