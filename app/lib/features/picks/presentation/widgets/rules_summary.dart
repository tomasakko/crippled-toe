import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';
import 'package:suite_ui/suite_ui.dart';

import '../../../../core/format/money.dart';
import '../../../../core/router/app_router.dart';
import '../../domain/money_rules.dart';

String profileLabel(RulesProfile profile) => switch (profile) {
  RulesProfile.starter => 'Starter',
  RulesProfile.riskTaker => 'Risk taker',
  RulesProfile.custom => 'Custom',
};

String budgetLabel(MoneyRules rules) => rules.hasBudget
    ? '${formatWholeEur(rules.budgetEur)} / ${rules.periodWord}'
    : 'No fixed budget';

/// One line of the rules summary, with the setup step that changes it.
typedef RulesSummaryRow = ({String label, String value, int step});

List<RulesSummaryRow> rulesSummaryRows(MoneyRules rules) => [
  (label: 'Profile', value: profileLabel(rules.profile), step: 1),
  (label: 'Budget', value: budgetLabel(rules), step: 2),
  (
    label: 'Big / small coins',
    value: '${rules.bigCoinSharePercent} / ${100 - rules.bigCoinSharePercent}',
    step: 3,
  ),
  (label: 'Max in one coin', value: '${rules.maxPerCoinPercent}%', step: 3),
  (label: 'Smallest buy', value: formatWholeEur(rules.minBuyEur), step: 3),
  (
    label: 'Steady buying',
    value: !rules.isSteadyBuying
        ? 'Off'
        : rules.steadyBuyingFrequency == BuyFrequency.week
        ? 'Weekly'
        : 'Monthly',
    step: 4,
  ),
  (
    label: 'Cool-down',
    value: rules.hasCoolDown ? 'After +${rules.coolDownJumpPercent}%' : 'Off',
    step: 4,
  ),
  (label: 'Max per suggestion', value: '${rules.maxPerPickPercent}%', step: 4),
];

/// The rules as label/value lines; tapping a line calls [onEdit] with its setup step.
class RulesSummaryList extends StatelessWidget {
  const RulesSummaryList({super.key, required this.rules, this.onEdit});

  final MoneyRules rules;
  final ValueChanged<int>? onEdit;

  @override
  Widget build(BuildContext context) {
    final text = Theme.of(context).textTheme;
    final onEdit = this.onEdit;
    return Column(
      children: [
        for (final row in rulesSummaryRows(rules))
          InkWell(
            onTap: onEdit == null ? null : () => onEdit(row.step),
            child: Semantics(
              button: onEdit != null,
              label: onEdit == null ? null : 'Change ${row.label}, now ${row.value}',
              excludeSemantics: onEdit != null,
              child: Padding(
                padding: const EdgeInsets.symmetric(vertical: Tokens.space3),
                child: Row(
                  children: [
                    Expanded(child: Text(row.label, style: text.bodyMedium)),
                    Text(row.value, style: text.titleSmall),
                    if (onEdit != null) ...[
                      const SizedBox(width: Tokens.space3),
                      Icon(
                        Icons.edit,
                        size: Tokens.sizeIconSm,
                        color: SuiteColors.of(context).textMuted,
                      ),
                    ],
                  ],
                ),
              ),
            ),
          ),
      ],
    );
  }
}

/// Settings panel: the current money rules and a way to change them.
class MoneyRulesPanel extends StatelessWidget {
  const MoneyRulesPanel({super.key, required this.rules, required this.isSet});

  final MoneyRules rules;
  final bool isSet;

  @override
  Widget build(BuildContext context) {
    final text = Theme.of(context).textTheme;
    final colors = SuiteColors.of(context);
    return SuitePanel(
      key: const Key('money-rules-panel'),
      padding: const EdgeInsets.all(Tokens.space55),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          Text(
            'MONEY RULES',
            style: text.headlineSmall?.copyWith(fontSize: Tokens.fontSizeLg, color: colors.accent),
          ),
          const SizedBox(height: Tokens.space3),
          Text(
            isSet ? 'Picks stay inside these rules.' : 'Not set yet: picks use the Starter rules.',
            style: text.bodyMedium,
          ),
          const SizedBox(height: Tokens.space4),
          RulesSummaryList(rules: rules),
          const SizedBox(height: Tokens.space4),
          OutlinedButton(
            key: const Key('change-rules'),
            onPressed: () => context.push(AppRoutes.setup),
            child: Text(isSet ? 'Change rules' : 'Set your money rules'),
          ),
        ],
      ),
    );
  }
}
