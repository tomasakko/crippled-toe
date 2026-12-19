import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:material_ui/material_ui.dart';
import 'package:suite_ui/suite_ui.dart';

import '../../../../core/format/time.dart';
import '../../domain/coin_news.dart';
import '../news_providers.dart';

/// One article: its number (the take refers to it), source, age and headline. Opens in the browser.
class ArticleTile extends ConsumerWidget {
  const ArticleTile({super.key, required this.number, required this.article, required this.now});

  final int number;
  final NewsArticle article;
  final DateTime now;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final colors = SuiteColors.of(context);
    final text = Theme.of(context).textTheme;
    final shape = SuiteStyle.of(context).panelShape(cut: Tokens.cutMd);

    return Semantics(
      link: true,
      child: Material(
        type: MaterialType.transparency,
        child: InkWell(
          key: Key('article-$number'),
          customBorder: shape,
          onTap: () => ref.read(openLinkProvider)(article.url),
          child: SuitePanel(
            cut: Tokens.cutMd,
            padding: const EdgeInsets.symmetric(horizontal: Tokens.space6, vertical: Tokens.space5),
            child: Row(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Text('$number', style: text.labelMedium?.copyWith(color: colors.accent)),
                const SizedBox(width: Tokens.space5),
                Expanded(
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      Text(
                        '${article.source} · ${formatAgo(article.publishedAt, now)}',
                        style: text.bodySmall,
                      ),
                      const SizedBox(height: Tokens.space2),
                      Text(article.title, style: text.titleSmall),
                    ],
                  ),
                ),
                const SizedBox(width: Tokens.space4),
                Icon(Icons.open_in_new, size: Tokens.sizeIconSm, color: colors.textMuted),
              ],
            ),
          ),
        ),
      ),
    );
  }
}
