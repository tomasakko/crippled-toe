import 'package:material_ui/material_ui.dart';
import 'package:suite_ui/suite_ui.dart';

/// One page of a guide: a title, a short text and, if it helps, something to look at or try.
@immutable
class GuideStep {
  const GuideStep({
    required this.icon,
    required this.title,
    required this.body,
    this.extra,
    this.isOptional = false,
  });

  final IconData icon;
  final String title;
  final String body;
  final Widget? extra;

  /// Something to try, with its own button; the guide's button then says "Skip this step".
  final bool isOptional;
}

/// Walks through [steps] one at a time inside a suite sheet.
class GuideSheet extends StatelessWidget {
  const GuideSheet({
    super.key,
    required this.title,
    required this.steps,
    required this.step,
    required this.onStep,
  });

  final String title;
  final List<GuideStep> steps;

  /// The position in [steps] of the page that shows.
  final int step;
  final ValueChanged<int> onStep;

  @override
  Widget build(BuildContext context) {
    final current = steps[step];
    final extra = current.extra;
    final text = Theme.of(context).textTheme;
    return Padding(
      // Keeps the text fields and buttons above the on-screen keyboard.
      padding: EdgeInsets.only(bottom: MediaQuery.viewInsetsOf(context).bottom),
      child: Column(
        mainAxisSize: MainAxisSize.min,
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          SuiteSheetHeader(title: title, subtitle: 'Step ${step + 1} of ${steps.length}'),
          LinearProgressIndicator(value: (step + 1) / steps.length),
          Flexible(
            child: SingleChildScrollView(
              key: ValueKey(step), // each step starts at the top
              padding: const EdgeInsets.all(Tokens.space55),
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.stretch,
                children: [
                  Row(
                    children: [
                      Icon(
                        current.icon,
                        size: Tokens.sizeIconLg,
                        color: SuiteColors.of(context).accent,
                      ),
                      const SizedBox(width: Tokens.space4),
                      Expanded(child: Text(current.title, style: text.titleLarge)),
                    ],
                  ),
                  const SizedBox(height: Tokens.space4),
                  Text(
                    current.body,
                    style: text.bodyMedium?.copyWith(height: Tokens.fontLineHeightRelaxed),
                  ),
                  if (extra != null) ...[const SizedBox(height: Tokens.space5), extra],
                ],
              ),
            ),
          ),
          _GuideButtons(
            onBack: step == 0 ? null : () => onStep(step - 1),
            onNext: step == steps.length - 1
                ? () => Navigator.pop(context)
                : () => onStep(step + 1),
            isLast: step == steps.length - 1,
            isOptional: current.isOptional,
          ),
        ],
      ),
    );
  }
}

class _GuideButtons extends StatelessWidget {
  const _GuideButtons({
    required this.onBack,
    required this.onNext,
    required this.isLast,
    required this.isOptional,
  });

  final VoidCallback? onBack;
  final VoidCallback onNext;
  final bool isLast;
  final bool isOptional;

  static const _nextKey = Key('guide-next');

  @override
  Widget build(BuildContext context) {
    final onBack = this.onBack;
    return Padding(
      padding: const EdgeInsets.fromLTRB(
        Tokens.space55,
        Tokens.space3,
        Tokens.space55,
        Tokens.space55,
      ),
      child: Row(
        children: [
          Expanded(
            child: onBack == null
                ? TextButton(
                    key: const Key('guide-skip'),
                    onPressed: () => Navigator.pop(context),
                    child: const Text('Skip'),
                  )
                : TextButton(
                    key: const Key('guide-back'),
                    onPressed: onBack,
                    child: const Text('Back'),
                  ),
          ),
          const SizedBox(width: Tokens.space4),
          Expanded(
            child: isOptional
                ? OutlinedButton(
                    key: _nextKey,
                    onPressed: onNext,
                    child: const Text('Skip this step'),
                  )
                : FilledButton(
                    key: _nextKey,
                    onPressed: onNext,
                    child: Text(isLast ? 'Got it' : 'Next'),
                  ),
          ),
        ],
      ),
    );
  }
}
