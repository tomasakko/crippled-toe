import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../../../core/config/app_config.dart';
import '../data/api_portfolio_repository.dart';
import '../data/sample_portfolios.dart';
import '../domain/holding.dart';
import '../domain/portfolio_repository.dart';

/// The backend in normal runs, sample data in demo mode. Tests and Widgetbook
/// swap it with an override.
final portfolioRepositoryProvider = Provider<PortfolioRepository>((ref) {
  if (AppConfig.demoData) return SamplePortfolioRepository();
  return ApiPortfolioRepository(baseUrl: Uri.parse(AppConfig.apiBaseUrl));
});

final portfolioProvider = FutureProvider<Portfolio>(
  (ref) => ref.watch(portfolioRepositoryProvider).fetchPortfolio(),
);

/// The 1D / 1W / 1Y toggle on the portfolio screen.
final changePeriodProvider = NotifierProvider<ChangePeriodNotifier, ChangePeriod>(
  ChangePeriodNotifier.new,
);

class ChangePeriodNotifier extends Notifier<ChangePeriod> {
  @override
  ChangePeriod build() => ChangePeriod.day;

  void select(ChangePeriod period) => state = period;
}
