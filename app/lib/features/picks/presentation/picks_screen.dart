import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';
import 'package:suite_ui/suite_ui.dart';

import '../../../core/format/money.dart';
import '../../../core/router/app_router.dart';
import '../../../core/widgets/load_error_panel.dart';
import '../../../core/widgets/split_wrap.dart';
import '../domain/pick.dart';
import 'picks_providers.dart';
import 'widgets/pick_card.dart';
import 'widgets/rules_summary.dart';

/// Picks: buy or hold per coin with a euro amount inside the user's money rules,
/// plus "Start with" ideas for coins they don't hold yet.
class PicksScreen extends ConsumerWidget {
  const PicksScreen({super.key});

  @override
  Widget build(BuildContext context, WidgetRef ref) => Scaffold(
    appBar: AppBar(
      title: const Text('PICKS'),
      actions: [
        SuiteIconButton(
          icon: Icons.refresh,
          label: 'Refresh picks',
          onPressed: () => ref.invalidate(picksProvider),
        ),
        const SizedBox(width: Tokens.space4),
      ],
    ),
    body: switch (ref.watch(picksProvider)) {
      AsyncValue(:final value?, isLoading: false) => _PicksBody(result: value),
      AsyncValue(:final error?, isLoading: false) => ListView(
        padding: const EdgeInsets.all(Tokens.space55),
        children: [
          LoadErrorPanel(
            key: const Key('picks-unreachable'),
            title: "CAN'T LOAD YOUR PICKS",
            error: error,
            onRetry: () => ref.invalidate(picksProvider),
          ),
        ],
      ),
      _ => const _Loading(),
    },
  );
}

class _Loading extends StatelessWidget {
  const _Loading();

  @override
  Widget build(BuildContext context) => Center(
    child: Padding(
      padding: const EdgeInsets.all(Tokens.space55),
      child: Column(
        mainAxisSize: MainAxisSize.min,
        children: [
          const CircularProgressIndicator(),
          const SizedBox(height: Tokens.space5),
          Text(
            'Reading the news for every coin. The first picks of the day can take a minute.',
            textAlign: TextAlign.center,
            style: Theme.of(context).textTheme.bodyMedium,
          ),
        ],
      ),
    ),
  );
}

class _PicksBody extends ConsumerWidget {
  const _PicksBody({required this.result});

  final PicksResult result;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final text = Theme.of(context).textTheme;
    final scores = ref.watch(pickScoresProvider).value ?? const [];
    final held = result.forYourCoins;
    final ideas = result.startWith;

    return ListView(
      padding: const EdgeInsets.all(Tokens.space55),
      children: [
        Center(
          child: ConstrainedBox(
            constraints: const BoxConstraints(maxWidth: Tokens.sizeContentMax),
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.stretch,
              children: [
                if (!result.isRulesSet) ...[
                  SuitePanel(
                    key: const Key('set-rules'),
                    child: Column(
                      crossAxisAlignment: CrossAxisAlignment.stretch,
                      children: [
                        Text(
                          'These picks follow the Starter rules. Set your own money rules so the amounts fit you.',
                          style: text.bodyMedium,
                        ),
                        const SizedBox(height: Tokens.space4),
                        FilledButton(
                          onPressed: () => context.push(AppRoutes.setup),
                          child: const Text('Set your money rules'),
                        ),
                      ],
                    ),
                  ),
                  const SizedBox(height: Tokens.space5),
                ],
                _BudgetPanel(result: result),
                for (final warning in result.warnings) ...[
                  const SizedBox(height: Tokens.space4),
                  SuiteNotice(text: warning),
                ],
                if (result.picks.isEmpty) ...[
                  const SizedBox(height: Tokens.space6),
                  Text(
                    'No picks right now: no coin has a clear signal inside your rules.',
                    style: text.bodyMedium,
                  ),
                ],
                if (held.isNotEmpty) _Section(title: 'FOR YOUR COINS', picks: held),
                if (ideas.isNotEmpty) _Section(title: 'START WITH', picks: ideas),
                const SizedBox(height: Tokens.space6),
                Text(
                  'Not financial advice. Every pick is logged, so you can see later how often the picks were right.',
                  style: text.bodySmall,
                ),
                for (final score in scores)
                  if (score.judged > 0) ...[
                    const SizedBox(height: Tokens.space2),
                    Text(
                      describeScore(score),
                      key: Key('score-${score.days}'),
                      style: text.bodySmall,
                    ),
                  ],
              ],
            ),
          ),
        ),
      ],
    );
  }
}

class _BudgetPanel extends StatelessWidget {
  const _BudgetPanel({required this.result});

  final PicksResult result;

  @override
  Widget build(BuildContext context) {
    final text = Theme.of(context).textTheme;
    final colors = SuiteColors.of(context);
    final rules = result.rules;
    return SuitePanel(
      key: const Key('budget-panel'),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Text(
            rules.hasBudget ? 'BUDGET THIS ${rules.periodWord.toUpperCase()}' : 'NO FIXED BUDGET',
            style: text.labelSmall?.copyWith(color: colors.accent),
          ),
          const SizedBox(height: Tokens.space2),
          Text(
            switch (result.budgetLeftEur) {
              final left? when rules.hasBudget =>
                '${formatWholeEur(result.suggestedTotalEur)} suggested of ${formatWholeEur(left)} left',
              _ => '${formatWholeEur(result.suggestedTotalEur)} suggested',
            },
            style: text.titleLarge?.copyWith(
              fontSize: Tokens.fontSizeXl,
              fontWeight: Tokens.fontWeightBold,
            ),
          ),
          const SizedBox(height: Tokens.space2),
          Text(
            [
              if (rules.hasBudget)
                'Bought ${formatWholeEur(result.spentThisPeriodEur)} of ${formatWholeEur(rules.budgetEur)} this ${rules.periodWord}',
              '${formatEur(result.cashEur)} cash ready',
            ].join(' · '),
            key: const Key('budget-spent'),
            style: text.bodyMedium,
          ),
          const SizedBox(height: Tokens.space2),
          Text(
            'Profile: ${profileLabel(rules.profile)} · Max in one coin: ${rules.maxPerCoinPercent}%',
            style: text.bodySmall,
          ),
        ],
      ),
    );
  }
}

/// How the picks did at one age, next to simply buying Bitcoin and Ethereum.
String describeScore(PickScore score) {
  final hits = 'After ${score.days} days, ${score.right} of ${score.judged} picks were right.';
  return switch ((score.buysChangePercent, score.basketChangePercent)) {
    (final buys?, final basket?) =>
      '$hits The buys moved ${formatChange(buys)} on average; the same euros in Bitcoin and '
          'Ethereum moved ${formatChange(basket)}. Fees are not counted.',
    _ => hits,
  };
}

/// A titled group of pick cards: one column on phones, two side by side from the split breakpoint.
class _Section extends StatelessWidget {
  const _Section({required this.title, required this.picks});

  final String title;
  final List<Pick> picks;

  @override
  Widget build(BuildContext context) => Column(
    crossAxisAlignment: CrossAxisAlignment.stretch,
    children: [
      const SizedBox(height: Tokens.space6),
      Text(title, style: Theme.of(context).textTheme.labelSmall),
      const SizedBox(height: Tokens.space4),
      SplitWrap(children: [for (final pick in picks) PickCard(pick: pick)]),
    ],
  );
}
