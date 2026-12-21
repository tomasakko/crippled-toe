import 'package:flutter/gestures.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:material_ui/material_ui.dart';
import 'package:suite_ui/suite_ui.dart';

import '../../domain/coin_news.dart';
import '../news_providers.dart';

/// [text] with the words of each link underlined; tapping them opens the article.
/// A quote that isn't in the text, or overlaps an earlier one, stays plain.
class LinkedText extends ConsumerStatefulWidget {
  const LinkedText({super.key, required this.text, required this.links, this.style, this.maxLines});

  final String text;
  final List<SummaryLink> links;
  final TextStyle? style;
  final int? maxLines;

  @override
  ConsumerState<LinkedText> createState() => _LinkedTextState();
}

class _LinkedTextState extends ConsumerState<LinkedText> {
  final _recognizers = <TapGestureRecognizer>[];

  @override
  void dispose() {
    _disposeRecognizers();
    super.dispose();
  }

  void _disposeRecognizers() {
    for (final r in _recognizers) {
      r.dispose();
    }
    _recognizers.clear();
  }

  @override
  Widget build(BuildContext context) {
    _disposeRecognizers();
    final linkStyle = widget.style?.copyWith(
      color: SuiteColors.of(context).accent,
      decoration: TextDecoration.underline,
      decorationColor: SuiteColors.of(context).accent,
    );
    final spans = <InlineSpan>[];
    var at = 0;
    for (final (start, link) in _placed()) {
      if (start < at) continue;
      if (start > at) spans.add(TextSpan(text: widget.text.substring(at, start)));
      final recognizer = TapGestureRecognizer()..onTap = () => ref.read(openLinkProvider)(link.url);
      _recognizers.add(recognizer);
      spans.add(
        TextSpan(
          text: link.quote,
          style: linkStyle,
          recognizer: recognizer,
          semanticsLabel: '${link.quote}, opens the article',
        ),
      );
      at = start + link.quote.length;
    }
    if (at < widget.text.length) spans.add(TextSpan(text: widget.text.substring(at)));

    return Text.rich(
      TextSpan(children: spans),
      style: widget.style,
      maxLines: widget.maxLines,
      overflow: widget.maxLines == null ? null : TextOverflow.ellipsis,
    );
  }

  /// Each link with where its quote first starts in the text, in reading order.
  List<(int, SummaryLink)> _placed() => [
    for (final link in widget.links)
      if (link.quote.isNotEmpty) (widget.text.indexOf(link.quote), link),
  ].where((placed) => placed.$1 >= 0).toList()..sort((a, b) => a.$1.compareTo(b.$1));
}
