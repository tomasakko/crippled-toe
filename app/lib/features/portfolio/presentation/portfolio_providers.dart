import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../data/sample_portfolio_repository.dart';
import '../domain/holding.dart';
import '../domain/portfolio_repository.dart';

/// Swap this for the real repository (or a fake in tests) with an override.
final portfolioRepositoryProvider = Provider<PortfolioRepository>(
  (ref) => const SamplePortfolioRepository(),
);

final portfolioProvider = FutureProvider<Portfolio>(
  (ref) => ref.watch(portfolioRepositoryProvider).fetchPortfolio(),
);
