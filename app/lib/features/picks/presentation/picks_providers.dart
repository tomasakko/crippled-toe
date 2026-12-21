import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../../../core/api/backend_providers.dart';
import '../../../core/config/app_config.dart';
import '../../portfolio/presentation/portfolio_providers.dart';
import '../data/api_picks_repository.dart';
import '../data/sample_picks.dart';
import '../domain/money_rules.dart';
import '../domain/pick.dart';

/// Whether picks, money rules and euro amounts show. Off in an information-only
/// build, or when the backend says so (`Recommendations:Enabled=false`). Until the
/// backend answers, or when it can't, the build setting decides.
final recommendationsEnabledProvider = Provider<bool>((ref) {
  if (!AppConfig.recommendations) return false;
  if (AppConfig.demoData) return true;
  return ref.watch(_backendRecommendationsProvider).value ?? true;
});

final _backendRecommendationsProvider = FutureProvider<bool>((ref) async {
  final info = await ref.watch(backendClientProvider).getJson('/api/info');
  return info['recommendations'] as bool? ?? true;
});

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

/// Fetched again when the wallet changes, so a buy or a deposit shows up in the picks.
final picksProvider = FutureProvider<PicksResult>((ref) {
  ref.listen(portfolioProvider.select((p) => p.value?.walletKey), (previous, next) {
    if (previous != null && next != null && previous != next) ref.invalidateSelf();
  });
  return ref.watch(picksRepositoryProvider).fetchPicks();
});

final pickTrackRecordProvider = FutureProvider<PickTrackRecord>(
  (ref) => ref.watch(picksRepositoryProvider).fetchTrackRecord(),
);

/// The pick for one coin once picks are loaded, for the news sheet; null when recommendations are off.
final pickForCoinProvider = Provider.family<Pick?, String>(
  (ref, symbol) => ref.watch(recommendationsEnabledProvider)
      ? ref.watch(picksProvider.select((p) => p.value?.forCoin(symbol)))
      : null,
);
