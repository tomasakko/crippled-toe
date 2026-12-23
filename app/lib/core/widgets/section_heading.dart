import 'package:material_ui/material_ui.dart';
import 'package:suite_ui/suite_ui.dart';

/// The accent heading above a list or at the top of a panel, e.g. `YOUR COINS`.
class SectionHeading extends StatelessWidget {
  const SectionHeading(this.text, {super.key});

  final String text;

  @override
  Widget build(BuildContext context) => Semantics(
    header: true,
    child: Text(
      text,
      style: Theme.of(context).textTheme.headlineSmall
          ?.copyWith(fontSize: Tokens.fontSizeLg, color: SuiteColors.of(context).accent),
    ),
  );
}
