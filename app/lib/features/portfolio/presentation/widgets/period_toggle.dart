import 'package:material_ui/material_ui.dart';
import 'package:suite_ui/suite_ui.dart';

import '../../domain/holding.dart';

/// The 1D / 1W / 1Y switch above the portfolio.
class PeriodToggle extends StatelessWidget {
  const PeriodToggle({super.key, required this.selected, required this.onChanged});

  final ChangePeriod selected;
  final ValueChanged<ChangePeriod> onChanged;

  @override
  Widget build(BuildContext context) => SuiteSegmentedControl<ChangePeriod>(
    semanticLabel: 'Period',
    segments: [
      for (final period in ChangePeriod.values)
        SuiteSegment(value: period, label: period.label, key: Key('period-${period.label}')),
    ],
    selected: selected,
    onChanged: onChanged,
  );
}
