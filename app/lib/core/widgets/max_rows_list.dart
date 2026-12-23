import 'package:material_ui/material_ui.dart';
import 'package:suite_ui/suite_ui.dart';

/// Rows with a gap between them. With more than [maxVisible] rows, it is
/// as tall as the first [maxVisible] and the rest scroll inside it.
class MaxRowsList extends StatefulWidget {
  const MaxRowsList({
    super.key,
    required this.children,
    this.maxVisible = 6,
    this.gap = Tokens.space3,
  });

  final List<Widget> children;
  final int maxVisible;
  final double gap;

  @override
  State<MaxRowsList> createState() => _MaxRowsListState();
}

class _MaxRowsListState extends State<MaxRowsList> {
  final _column = GlobalKey();
  final _firstHidden = GlobalKey();
  final _scroll = ScrollController();

  /// Height of the first rows, measured after each layout: it changes with the window and the text size.
  double? _height;

  @override
  void dispose() {
    _scroll.dispose();
    super.dispose();
  }

  bool get _overflows => widget.children.length > widget.maxVisible;

  @override
  Widget build(BuildContext context) {
    final column = Column(
      key: _column,
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        for (final (i, row) in widget.children.indexed) ...[
          if (i > 0) SizedBox(height: widget.gap),
          if (i == widget.maxVisible) KeyedSubtree(key: _firstHidden, child: row) else row,
        ],
      ],
    );
    if (!_overflows) return column;

    return LayoutBuilder(
      builder: (context, _) {
        WidgetsBinding.instance.addPostFrameCallback((_) => _measure());
        final height = _height;
        if (height == null) return column;
        return SizedBox(
          height: height,
          child: Scrollbar(
            controller: _scroll,
            thumbVisibility: true,
            child: SingleChildScrollView(
              controller: _scroll,
              // Keeps the scrollbar clear of the rows' buttons.
              padding: const EdgeInsets.only(right: Tokens.space4),
              child: column,
            ),
          ),
        );
      },
    );
  }

  void _measure() {
    final row = _firstHidden.currentContext?.findRenderObject() as RenderBox?;
    final list = _column.currentContext?.findRenderObject() as RenderBox?;
    if (!mounted || row == null || list == null) return;
    final height = row.localToGlobal(Offset.zero, ancestor: list).dy - widget.gap;
    if (height != _height) setState(() => _height = height);
  }
}
