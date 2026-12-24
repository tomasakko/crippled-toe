import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';
import 'package:suite_ui/suite_ui.dart';

import '../../../core/format/euro_input.dart';
import '../../../core/router/app_router.dart';
import '../../../core/widgets/load_error_panel.dart';
import '../domain/money_rules.dart';
import 'picks_providers.dart';
import 'widgets/rules_summary.dart';

/// The money rules questions: welcome, profile, budget, spread, safety brakes and a summary.
class RulesSetupScreen extends ConsumerWidget {
  const RulesSetupScreen({super.key});

  @override
  Widget build(BuildContext context, WidgetRef ref) => switch (ref.watch(rulesProvider)) {
    AsyncValue(:final value?) => RulesSetupFlow(view: value),
    AsyncValue(:final error?) => Scaffold(
      appBar: AppBar(title: const Text('SETUP')),
      body: Padding(
        padding: const EdgeInsets.all(Tokens.space55),
        child: LoadErrorPanel(
          title: "CAN'T LOAD YOUR RULES",
          error: error,
          onRetry: () => ref.invalidate(rulesProvider),
        ),
      ),
    ),
    _ => const Scaffold(body: Center(child: CircularProgressIndicator())),
  };
}

class RulesSetupFlow extends ConsumerStatefulWidget {
  const RulesSetupFlow({super.key, required this.view, this.startStep = 0});

  final RulesView view;
  final int startStep;

  @override
  ConsumerState<RulesSetupFlow> createState() => _RulesSetupFlowState();
}

class _RulesSetupFlowState extends ConsumerState<RulesSetupFlow> {
  static const lastStep = 5;
  static const budgetChoices = [25.0, 50.0, 100.0, 250.0, 500.0];
  static const minBuyChoices = [5.0, 10.0, 25.0, 50.0];
  static const jumpChoices = [10, 15, 25];
  static const capChoices = [10, 20, 50, 100];
  static const percentStep = 5;
  static const minBudget = 1.0;

  late var _step = widget.startStep;
  late var _rules = widget.view.rules;
  late final _ownAmount = TextEditingController(text: _ownAmountText);
  var _isSaving = false;
  String? _error;

  @override
  void dispose() {
    _ownAmount.dispose();
    super.dispose();
  }

  void _go(int step) => setState(() => _step = step.clamp(0, lastStep));

  /// Any change by hand makes the rules the user's own.
  void _change(MoneyRules Function(MoneyRules rules) edit) =>
      setState(() => _rules = edit(_rules).copyWith(profile: RulesProfile.custom));

  void _pickProfile(RulesProfile profile) => setState(() {
    if (profile == RulesProfile.custom) {
      _rules = _rules.copyWith(profile: RulesProfile.custom);
    } else {
      _usePreset(widget.view.preset(profile));
    }
  });

  void _usePreset(MoneyRules preset) {
    _rules = preset;
    _ownAmount.text = _ownAmountText;
  }

  /// The budget when it isn't one of the choices, for the "type your own" field.
  String get _ownAmountText {
    final budget = _rules.budgetEur;
    if (!_rules.hasBudget || budgetChoices.contains(budget)) return '';
    return budget == budget.roundToDouble() ? '${budget.round()}' : '$budget';
  }

  Future<void> _save() async {
    setState(() {
      _isSaving = true;
      _error = null;
    });
    try {
      await ref.read(rulesProvider.notifier).save(_rules);
      if (!mounted) return;
      if (context.canPop()) {
        context.pop();
      } else {
        context.go(AppRoutes.picks);
      }
    } on Object catch (e) {
      if (mounted) setState(() => _error = '$e');
    } finally {
      if (mounted) setState(() => _isSaving = false);
    }
  }

  @override
  Widget build(BuildContext context) {
    final text = Theme.of(context).textTheme;
    final error = _error;
    return Scaffold(
      appBar: AppBar(
        title: Text(_step == 0 ? 'SETUP' : 'STEP $_step OF $lastStep'),
        leading: _step > 0
            ? SuiteIconButton(
                icon: Icons.arrow_back,
                label: 'Back',
                onPressed: () => _go(_step - 1),
              )
            : null,
      ),
      body: SafeArea(
        top: false,
        child: Column(
          children: [
            LinearProgressIndicator(value: _step / lastStep),
            Expanded(
              child: ListView(
                key: ValueKey(_step), // each step starts at the top
                padding: const EdgeInsets.all(Tokens.space55),
                children: [
                  Center(
                    child: ConstrainedBox(
                      constraints: const BoxConstraints(maxWidth: Tokens.sizePanelMax),
                      child: Column(
                        crossAxisAlignment: CrossAxisAlignment.stretch,
                        children: [
                          ..._stepContent(text),
                          if (error != null) ...[
                            const SizedBox(height: Tokens.space5),
                            SuiteNotice(text: error),
                          ],
                        ],
                      ),
                    ),
                  ),
                ],
              ),
            ),
            Padding(
              padding: const EdgeInsets.all(Tokens.space55),
              child: ConstrainedBox(
                constraints: const BoxConstraints(maxWidth: Tokens.sizePanelMax),
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.stretch,
                  children: [
                    FilledButton(
                      key: const Key('setup-next'),
                      onPressed: _isSaving
                          ? null
                          : _step == lastStep
                          ? _save
                          : () => _go(_step + 1),
                      child: Text(switch (_step) {
                        0 => 'Start',
                        lastStep => 'Save and go',
                        _ => 'Continue',
                      }),
                    ),
                    if (_step < lastStep)
                      TextButton(
                        key: const Key('setup-skip'),
                        onPressed: () => setState(() {
                          _usePreset(widget.view.starter);
                          _step = lastStep;
                        }),
                        child: const Text('Skip, use Starter rules'),
                      ),
                  ],
                ),
              ),
            ),
          ],
        ),
      ),
    );
  }

  List<Widget> _stepContent(TextTheme text) {
    Widget title(String value) => Padding(
      padding: const EdgeInsets.only(bottom: Tokens.space4),
      child: Text(value, style: text.headlineSmall?.copyWith(fontSize: Tokens.fontSizeXl)),
    );
    Widget body(String value) => Padding(
      padding: const EdgeInsets.only(bottom: Tokens.space5),
      child: Text(value, style: text.bodyMedium?.copyWith(height: Tokens.fontLineHeightRelaxed)),
    );
    Widget label(String value) => Padding(
      padding: const EdgeInsets.only(top: Tokens.space5, bottom: Tokens.space3),
      child: Text(value, style: text.labelSmall),
    );
    final r = _rules;

    return switch (_step) {
      0 => [
        title('Let’s set your money rules.'),
        body(
          'A few quick questions decide how much the app suggests you put in, and when. '
          'It takes about a minute, and you can change everything later in Settings.',
        ),
        for (final line in const [
          'How much and how often you invest',
          'How you spread it over coins',
          'Safety brakes for wild days',
        ])
          body('■  $line'),
      ],
      1 => [
        title('What kind of investor are you?'),
        body(
          'Pick a profile to fill in the rules for you. You can still change each one in the next steps.',
        ),
        SuiteChoiceChips<RulesProfile>(
          semanticLabel: 'Profile',
          choices: [
            for (final p in RulesProfile.values)
              SuiteChoice(value: p, label: profileLabel(p), key: Key('profile-${p.name}')),
          ],
          selected: r.profile,
          onChanged: _pickProfile,
        ),
        const SizedBox(height: Tokens.space5),
        body(switch (r.profile) {
          RulesProfile.starter =>
            'New to crypto. Small, steady amounts, mostly big coins, brakes on.',
          RulesProfile.riskTaker =>
            'Experienced or money to spare. Bigger bets, more small coins, fewer brakes.',
          RulesProfile.custom => 'Set every rule yourself, starting from your current answers.',
        }),
      ],
      2 => [
        title('How do you invest?'),
        body('Some people set money aside every month, others just buy when they feel like it.'),
        SuiteSegmentedControl<BudgetPeriod>(
          semanticLabel: 'Budget',
          segments: const [
            SuiteSegment(value: BudgetPeriod.month, label: 'Monthly'),
            SuiteSegment(value: BudgetPeriod.week, label: 'Weekly'),
            SuiteSegment(value: BudgetPeriod.none, label: 'No fixed budget'),
          ],
          selected: r.budgetPeriod,
          onChanged: (period) => _change((r) => r.copyWith(budgetPeriod: period)),
        ),
        if (r.hasBudget) ...[
          label('AMOUNT PER ${r.periodWord.toUpperCase()}'),
          SuiteChoiceChips<double>(
            semanticLabel: 'Amount per ${r.periodWord}',
            choices: [for (final v in budgetChoices) SuiteChoice(value: v, label: '€${v.round()}')],
            selected: budgetChoices.contains(r.budgetEur) ? r.budgetEur : null,
            onChanged: (amount) {
              _ownAmount.clear();
              _change((r) => r.copyWith(budgetEur: amount));
            },
          ),
          const SizedBox(height: Tokens.space5),
          TextField(
            key: const Key('own-amount'),
            controller: _ownAmount,
            keyboardType: const TextInputType.numberWithOptions(decimal: true),
            inputFormatters: [euroInputFormatter],
            decoration: const InputDecoration(labelText: 'Or type your own (€)'),
            onChanged: (value) {
              final amount = parseEur(value);
              if (amount == null || amount < minBudget) return;
              _change((r) => r.copyWith(budgetEur: amount));
            },
          ),
        ] else ...[
          const SizedBox(height: Tokens.space5),
          body(
            'No problem. Picks will then suggest amounts based on your max per coin and smallest buy, without a monthly limit.',
          ),
        ],
      ],
      3 => [
        title('How do you spread it?'),
        body(
          '“Big coins” are Bitcoin and Ethereum. “Small coins” are everything else, which swing harder.',
        ),
        label('BIG COINS / SMALL COINS: ${r.bigCoinSharePercent} / ${100 - r.bigCoinSharePercent}'),
        Slider(
          value: r.bigCoinSharePercent.toDouble(),
          max: 100,
          divisions: 100 ~/ percentStep,
          label: '${r.bigCoinSharePercent} / ${100 - r.bigCoinSharePercent}',
          semanticFormatterCallback: (v) => '${v.round()}% big coins',
          onChanged: (v) => _change((r) => r.copyWith(bigCoinSharePercent: v.round())),
        ),
        label('MAX IN ONE COIN: ${r.maxPerCoinPercent}%'),
        Slider(
          value: r.maxPerCoinPercent.toDouble(),
          min: percentStep.toDouble(),
          max: 100,
          divisions: 100 ~/ percentStep - 1,
          label: '${r.maxPerCoinPercent}%',
          semanticFormatterCallback: (v) => '${v.round()}% max in one coin',
          onChanged: (v) => _change((r) => r.copyWith(maxPerCoinPercent: v.round())),
        ),
        body('No single coin gets more than this share of your money.'),
        label('SMALLEST BUY'),
        SuiteChoiceChips<double>(
          semanticLabel: 'Smallest buy',
          choices: [for (final v in minBuyChoices) SuiteChoice(value: v, label: '€${v.round()}')],
          selected: r.minBuyEur,
          onChanged: (v) => _change((r) => r.copyWith(minBuyEur: v)),
        ),
        const SizedBox(height: Tokens.space3),
        body('Skip suggestions below this, so fees don’t eat your buys.'),
      ],
      4 => [
        title('Safety brakes'),
        body('Rules that keep you calm when prices go wild.'),
        _SwitchRow(
          title: 'Steady buying',
          subtitle: 'Buy a fixed bit of Bitcoin and Ethereum on a schedule, whatever the news',
          value: r.isSteadyBuying,
          onChanged: (on) => _change((r) => r.copyWith(isSteadyBuying: on)),
        ),
        if (r.isSteadyBuying)
          SuiteChoiceChips<BuyFrequency>(
            semanticLabel: 'Steady buying frequency',
            choices: const [
              SuiteChoice(value: BuyFrequency.week, label: 'Weekly'),
              SuiteChoice(value: BuyFrequency.month, label: 'Monthly'),
            ],
            selected: r.steadyBuyingFrequency,
            onChanged: (f) => _change((r) => r.copyWith(steadyBuyingFrequency: f)),
          ),
        const SizedBox(height: Tokens.space5),
        _SwitchRow(
          title: 'Cool-down after big jumps',
          subtitle: 'Wait a day before buying a coin that just shot up',
          value: r.hasCoolDown,
          onChanged: (on) => _change((r) => r.copyWith(hasCoolDown: on)),
        ),
        if (r.hasCoolDown)
          SuiteChoiceChips<int>(
            semanticLabel: 'Cool-down jump',
            choices: [for (final v in jumpChoices) SuiteChoice(value: v, label: '+$v% in a day')],
            selected: r.coolDownJumpPercent,
            onChanged: (v) => _change((r) => r.copyWith(coolDownJumpPercent: v)),
          ),
        label('MAX PER SUGGESTION'),
        SuiteChoiceChips<int>(
          semanticLabel: 'Max per suggestion',
          choices: [for (final v in capChoices) SuiteChoice(value: v, label: '$v%')],
          selected: r.maxPerPickPercent,
          onChanged: (v) => _change((r) => r.copyWith(maxPerPickPercent: v)),
        ),
        const SizedBox(height: Tokens.space3),
        body('One pick can never use more than this share of your budget.'),
      ],
      _ => [
        title('Your money rules'),
        body('Check them once more. You can change any of them later in Settings.'),
        SuitePanel(
          child: RulesSummaryList(rules: r, onEdit: _go),
        ),
        const SizedBox(height: Tokens.space5),
        body('Not financial advice. The app only suggests, you decide.'),
      ],
    };
  }
}

class _SwitchRow extends StatelessWidget {
  const _SwitchRow({
    required this.title,
    required this.subtitle,
    required this.value,
    required this.onChanged,
  });

  final String title;
  final String subtitle;
  final bool value;
  final ValueChanged<bool> onChanged;

  @override
  Widget build(BuildContext context) {
    final text = Theme.of(context).textTheme;
    return Padding(
      padding: const EdgeInsets.only(bottom: Tokens.space3),
      child: Row(
        children: [
          Expanded(
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Text(title, style: text.titleSmall),
                Text(subtitle, style: text.bodySmall),
              ],
            ),
          ),
          const SizedBox(width: Tokens.space4),
          SuiteSwitch(value: value, onChanged: onChanged, semanticLabel: title),
        ],
      ),
    );
  }
}
