import 'package:material_ui/material_ui.dart';
import 'package:suite_ui/suite_ui.dart';

/// A screen's scrolling content, centred at a readable width on wide windows.
class PageListView extends StatelessWidget {
  const PageListView({super.key, required this.children, this.physics});

  final List<Widget> children;
  final ScrollPhysics? physics;

  @override
  Widget build(BuildContext context) => LayoutBuilder(
    builder: (context, constraints) => ListView(
      physics: physics,
      padding: EdgeInsets.symmetric(
        horizontal: constraints.maxWidth > Tokens.sizeContentMax + 2 * Tokens.space7
            ? (constraints.maxWidth - Tokens.sizeContentMax) / 2
            : Tokens.space55,
        vertical: Tokens.space4,
      ),
      children: children,
    ),
  );
}
