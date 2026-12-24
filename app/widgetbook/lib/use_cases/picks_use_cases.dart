import 'package:crippled_toe/features/picks/data/sample_picks.dart';
import 'package:crippled_toe/features/picks/domain/money_rules.dart';
import 'package:crippled_toe/features/picks/presentation/picks_providers.dart';
import 'package:crippled_toe/features/picks/presentation/rules_setup_screen.dart';
import 'package:crippled_toe/features/picks/presentation/widgets/pick_card.dart';
import 'package:crippled_toe/features/picks/presentation/widgets/rules_summary.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:material_ui/material_ui.dart';
import 'package:suite_ui/suite_ui.dart';
import 'package:widgetbook/widgetbook.dart' as wb;

const _setupSteps = ['Welcome', 'Profile', 'Budget', 'Spread', 'Safety brakes', 'Summary'];

/// The Picks screen's widgets and the money rules setup, with sample picks.
final picksFolder = wb.WidgetbookFolder(
  name: 'Picks',
  children: [
    wb.WidgetbookComponent(
      name: 'PickCard',
      useCases: [
        for (final (name, pick) in [
          ('Add more', SamplePicksRepository.samplePicks[0]),
          ('Hold', SamplePicksRepository.samplePicks[1]),
          ('Steady buy', SamplePicksRepository.samplePicks[2]),
          ('Not now', SamplePicksRepository.samplePicks[3]),
          ('New idea', SamplePicksRepository.newIdea),
          ('Mixed news', SamplePicksRepository.mixedNews),
        ])
          wb.WidgetbookUseCase(
            name: name,
            builder: (context) => _padded(PickCard(pick: pick)),
          ),
      ],
    ),
    wb.WidgetbookComponent(
      name: 'MoneyRulesPanel',
      useCases: [
        wb.WidgetbookUseCase(
          name: 'Starter',
          builder: (context) => _padded(
            MoneyRulesPanel(
              rules: SamplePicksRepository.starter,
              isSet: context.knobs.boolean(label: 'Rules saved', initialValue: true),
            ),
          ),
        ),
      ],
    ),
    wb.WidgetbookComponent(
      name: 'RulesSetupFlow',
      useCases: [
        wb.WidgetbookUseCase(
          name: 'Steps',
          builder: (context) {
            final step = context.knobs.object.dropdown<int>(
              label: 'Step',
              options: [for (var i = 0; i < _setupSteps.length; i++) i],
              labelBuilder: (i) => _setupSteps[i],
            );
            return ProviderScope(
              key: ValueKey(step),
              overrides: [picksRepositoryProvider.overrideWithValue(SamplePicksRepository())],
              child: RulesSetupFlow(
                startStep: step,
                view: const RulesView(
                  rules: SamplePicksRepository.starter,
                  isSet: false,
                  starter: SamplePicksRepository.starter,
                  riskTaker: SamplePicksRepository.riskTaker,
                ),
              ),
            );
          },
        ),
      ],
    ),
  ],
);

/// Pick cards open their sources through a provider, so they need a scope of their own.
Widget _padded(Widget child) => ProviderScope(
  child: SingleChildScrollView(padding: const EdgeInsets.all(Tokens.space55), child: child),
);
