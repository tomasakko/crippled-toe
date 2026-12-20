import 'package:material_ui/material_ui.dart';
import 'package:suite_ui/suite_ui.dart';

/// Children in one column on phones, two side by side from the split breakpoint.
class SplitWrap extends StatelessWidget {
  const SplitWrap({super.key, required this.children});

  final List<Widget> children;

  @override
  Widget build(BuildContext context) => LayoutBuilder(
    builder: (context, constraints) {
      final columns = constraints.maxWidth >= Tokens.breakpointSplit ? 2 : 1;
      final width = (constraints.maxWidth - Tokens.space5 * (columns - 1)) / columns;
      return Wrap(
        spacing: Tokens.space5,
        runSpacing: Tokens.space5,
        children: [for (final child in children) SizedBox(width: width, child: child)],
      );
    },
  );
}
