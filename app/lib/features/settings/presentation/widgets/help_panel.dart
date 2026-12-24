import 'package:material_ui/material_ui.dart';
import 'package:suite_ui/suite_ui.dart';

import '../../../../core/widgets/section_heading.dart';
import '../../../alerts/presentation/alerts_guide.dart';
import '../../../guide/presentation/app_guide.dart';

/// Opens the first-visit guides again.
class HelpPanel extends StatelessWidget {
  const HelpPanel({super.key});

  @override
  Widget build(BuildContext context) => SuitePanel(
    padding: const EdgeInsets.all(Tokens.space55),
    child: Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        const SectionHeading('HELP'),
        const SizedBox(height: Tokens.space4),
        OutlinedButton(
          key: const Key('open-app-guide'),
          onPressed: () => showAppGuide(context),
          child: const Text('Tour of the app'),
        ),
        const SizedBox(height: Tokens.space3),
        OutlinedButton(
          key: const Key('open-alerts-guide'),
          onPressed: () => showAlertsGuide(context),
          child: const Text('How alerts work'),
        ),
      ],
    ),
  );
}
