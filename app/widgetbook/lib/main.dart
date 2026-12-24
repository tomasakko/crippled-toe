import 'package:material_ui/material_ui.dart';
import 'package:widgetbook/widgetbook.dart' as wb;
import 'package:suite_ui/suite_ui.dart';

import 'use_cases/alerts_use_cases.dart';
import 'use_cases/core_use_cases.dart';
import 'use_cases/guide_use_cases.dart';
import 'use_cases/news_use_cases.dart';
import 'use_cases/picks_use_cases.dart';
import 'use_cases/portfolio_use_cases.dart';

void main() => runApp(const CrippledToeWidgetbook());

/// The component library. Every use case renders on the real cyber theme
/// and background, so what you see here is what the app shows.
class CrippledToeWidgetbook extends StatelessWidget {
  const CrippledToeWidgetbook({super.key, this.initialRoute = '/'});

  /// e.g. `/?path=portfolio/coinrow/sample-coins`; used by the smoke test.
  final String initialRoute;

  static const phone = wb.ViewportData(
    name: 'Phone 390×844',
    width: 390,
    height: 844,
    pixelRatio: 3,
    platform: TargetPlatform.android,
  );

  static const desktop = wb.ViewportData(
    name: 'Desktop 1440×900',
    width: 1440,
    height: 900,
    pixelRatio: 1,
    platform: TargetPlatform.windows,
  );

  @override
  Widget build(BuildContext context) {
    return wb.Widgetbook(
      initialRoute: initialRoute,
      appBuilder: (context, child) => MaterialApp(
        debugShowCheckedModeBanner: false,
        theme: SuiteTheme.cyber(),
        home: Material(type: MaterialType.transparency, child: child),
      ),
      addons: [
        wb.ViewportAddon([wb.Viewports.none, phone, desktop]),
        wb.TextScaleAddon(min: 1, max: 2),
        // Inside the viewport, so every use case sits on the app's background.
        wb.BuilderAddon(
          name: 'Cyber background',
          builder: (context, child) => SuiteBackground(child: child),
        ),
      ],
      directories: [
        coreFolder,
        portfolioFolder,
        newsFolder,
        picksFolder,
        alertsFolder,
        guideFolder,
      ],
    );
  }
}
