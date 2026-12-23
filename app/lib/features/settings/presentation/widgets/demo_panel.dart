import 'package:material_ui/material_ui.dart';
import 'package:suite_ui/suite_ui.dart';

import '../../../../core/widgets/section_heading.dart';

/// Takes the backend panel's place in demo mode, which has no backend.
class DemoPanel extends StatelessWidget {
  const DemoPanel({super.key});

  @override
  Widget build(BuildContext context) => SuitePanel(
    padding: const EdgeInsets.all(Tokens.space55),
    child: Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        const SectionHeading('DEMO'),
        const SizedBox(height: Tokens.space3),
        Text(
          'Everything here is made up: the wallet, the news and the picks, and the prices are simulated. '
          'Nothing is saved, and nothing is financial advice.',
          style: Theme.of(context).textTheme.bodyMedium,
        ),
      ],
    ),
  );
}
