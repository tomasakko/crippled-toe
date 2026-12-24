import 'package:crippled_toe/app.dart';
import 'package:crippled_toe/features/guide/domain/guide.dart';
import 'package:crippled_toe/features/guide/presentation/first_visit_guides.dart';
import 'package:crippled_toe/features/picks/domain/pick.dart';
import 'package:crippled_toe/features/portfolio/data/sample_portfolios.dart';
import 'package:crippled_toe/features/portfolio/presentation/portfolio_providers.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';

import 'alert_overrides.dart';
import 'fake_guide_store.dart';
import 'fake_live_prices.dart';
import 'pick_overrides.dart';

/// The whole app on sample data at [size], without a backend. [systemBars] is the room
/// the phone's own bars take, e.g. Android's navigation buttons.
Future<void> pumpApp(
  WidgetTester tester,
  Size size, {
  PicksRepository? picks,
  bool recommendations = true,
  Set<Guide> seenGuides = const {...Guide.values},
  FakeViewPadding systemBars = FakeViewPadding.zero,
}) async {
  tester.view.physicalSize = size;
  tester.view.devicePixelRatio = 1;
  tester.view.padding = systemBars;
  tester.view.viewPadding = systemBars;
  addTearDown(tester.view.reset);
  await tester.pumpWidget(
    ProviderScope(
      overrides: [
        portfolioRepositoryProvider.overrideWithValue(SamplePortfolioRepository()),
        livePriceSourceProvider.overrideWithValue(FakeLivePriceSource()),
        guideStoreProvider.overrideWithValue(FakeGuideStore(seenGuides)),
        ...alertOverrides(),
        ...pickOverrides(repository: picks, recommendations: recommendations),
      ],
      child: const CrippledToeApp(),
    ),
  );
  await tester.pumpAndSettle();
}
