import 'package:crippled_toe_widgetbook/main.dart';
import 'package:crippled_toe_widgetbook/use_cases/alerts_use_cases.dart';
import 'package:crippled_toe_widgetbook/use_cases/core_use_cases.dart';
import 'package:crippled_toe_widgetbook/use_cases/guide_use_cases.dart';
import 'package:crippled_toe_widgetbook/use_cases/news_use_cases.dart';
import 'package:crippled_toe_widgetbook/use_cases/picks_use_cases.dart';
import 'package:crippled_toe_widgetbook/use_cases/portfolio_use_cases.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart' show Size;
import 'package:widgetbook/widgetbook.dart' as wb;

/// Every use case path, e.g. `portfolio/coinrow/sample-coins`.
List<String> _paths(wb.WidgetbookNode node, [String prefix = '']) {
  final path = prefix.isEmpty ? node.name : '$prefix/${node.name}';
  final slug = path.toLowerCase().replaceAll(' ', '-');
  if (node is wb.WidgetbookUseCase) return [slug];
  if (node is wb.WidgetbookComponent) {
    return [for (final u in node.useCases) '$slug/${u.name.toLowerCase().replaceAll(' ', '-')}'];
  }
  return [for (final child in node.children ?? const <wb.WidgetbookNode>[]) ..._paths(child, path)];
}

void main() {
  final paths = [
    for (final folder in [
      coreFolder,
      portfolioFolder,
      newsFolder,
      picksFolder,
      alertsFolder,
      guideFolder,
    ])
      ..._paths(folder),
  ];

  test('finds all use cases', () => expect(paths.length, greaterThanOrEqualTo(25)));

  for (final path in paths) {
    testWidgets('use case builds: $path', (tester) async {
      tester.view.physicalSize = const Size(1600, 1000);
      tester.view.devicePixelRatio = 1;
      addTearDown(tester.view.reset);

      await tester.pumpWidget(CrippledToeWidgetbook(initialRoute: '/?path=$path'));
      await tester.pumpAndSettle();

      expect(tester.takeException(), isNull);
      expect(find.text('Welcome to Widgetbook'), findsNothing, reason: 'path $path did not open');
    });
  }
}
