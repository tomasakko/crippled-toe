import 'package:material_ui/material_ui.dart';
import 'package:suite_ui/suite_ui.dart';

import '../../domain/coin_news.dart';
import 'linked_text.dart';

/// "Good news" and "Bad news" lists side by side in reading order, each point
/// linked to its article, so the reader can weigh both.
class NewsPoints extends StatelessWidget {
  const NewsPoints({super.key, required this.upsides, required this.downsides});

  final List<NewsPoint> upsides;
  final List<NewsPoint> downsides;

  @override
  Widget build(BuildContext context) {
    final colors = SuiteColors.of(context);
    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        if (upsides.isNotEmpty)
          _PointList(title: '▲ GOOD NEWS', color: colors.gain, points: upsides),
        if (upsides.isNotEmpty && downsides.isNotEmpty) const SizedBox(height: Tokens.space4),
        if (downsides.isNotEmpty)
          _PointList(title: '▼ BAD NEWS', color: colors.loss, points: downsides),
      ],
    );
  }
}

class _PointList extends StatelessWidget {
  const _PointList({required this.title, required this.color, required this.points});

  final String title;
  final Color color;
  final List<NewsPoint> points;

  @override
  Widget build(BuildContext context) {
    final text = Theme.of(context).textTheme;
    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        Text(title, style: text.labelSmall?.copyWith(color: color)),
        for (final point in points)
          Padding(
            padding: const EdgeInsets.only(top: Tokens.space2),
            child: LinkedText(
              text: '• ${point.point}',
              links: [if (point.url case final url?) SummaryLink(quote: point.point, url: url)],
              style: text.bodyMedium,
            ),
          ),
      ],
    );
  }
}
