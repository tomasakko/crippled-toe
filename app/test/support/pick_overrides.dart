import 'package:crippled_toe/features/picks/data/sample_picks.dart';
import 'package:crippled_toe/features/picks/domain/pick.dart';
import 'package:crippled_toe/features/picks/presentation/picks_providers.dart';
import 'package:flutter_riverpod/misc.dart';

/// Picks and money rules without a backend; [recommendations] false is the information-only app.
List<Override> pickOverrides({PicksRepository? repository, bool recommendations = true}) => [
  picksRepositoryProvider.overrideWithValue(repository ?? SamplePicksRepository()),
  recommendationsEnabledProvider.overrideWithValue(recommendations),
];
