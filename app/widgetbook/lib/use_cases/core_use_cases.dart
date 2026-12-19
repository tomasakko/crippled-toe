import 'package:material_ui/material_ui.dart';
import 'package:widgetbook/widgetbook.dart' as wb;
import 'package:suite_ui/suite_ui.dart';

/// Components from the app suite's `suite_ui` library, on the cyber theme.
final coreFolder = wb.WidgetbookFolder(
  name: 'Core',
  children: [
    wb.WidgetbookComponent(
      name: 'SuitePanel',
      useCases: [
        wb.WidgetbookUseCase(
          name: 'Default',
          builder: (context) => _top(
            SuitePanel(
              cut: context.knobs.double.slider(
                label: 'Corner cut',
                initialValue: Tokens.cutLg,
                min: 0,
                max: 24,
              ),
              child: Text(context.knobs.string(label: 'Text', initialValue: 'Neon panel')),
            ),
          ),
        ),
        wb.WidgetbookUseCase(
          name: 'Coin tint',
          builder: (context) => _top(
            SuitePanel(
              tint: context.knobs.object.dropdown<Color>(
                label: 'Tint',
                options: const [
                  Tokens.colorCoinBtc,
                  Tokens.colorCoinEth,
                  Tokens.colorCoinSol,
                  Tokens.colorCoinAda,
                  Tokens.colorCoinXrp,
                  Tokens.colorChartSeries1,
                ],
                labelBuilder: (c) => switch (c) {
                  Tokens.colorCoinBtc => 'BTC',
                  Tokens.colorCoinEth => 'ETH',
                  Tokens.colorCoinSol => 'SOL',
                  Tokens.colorCoinAda => 'ADA',
                  Tokens.colorCoinXrp => 'XRP',
                  _ => 'Series 1',
                },
              ),
              cut: Tokens.cutMd,
              child: const Text('Tinted in a coin colour'),
            ),
          ),
        ),
      ],
    ),
    wb.WidgetbookComponent(
      name: 'SuiteIconButton',
      useCases: [
        wb.WidgetbookUseCase(
          name: 'Default',
          builder: (context) => _top(
            SuiteIconButton(
              icon: Icons.article_outlined,
              label: 'News and AI take for Bitcoin',
              count: context.knobs.int.slider(label: 'Count', initialValue: 2, min: 0, max: 12),
              onPressed: context.knobs.boolean(label: 'Disabled') ? null : () {},
            ),
          ),
        ),
      ],
    ),
    wb.WidgetbookComponent(
      name: 'SuiteMessagePanel',
      useCases: [
        wb.WidgetbookUseCase(
          name: 'Custom',
          builder: (context) => _top(
            SuiteMessagePanel(
              title: context.knobs.string(label: 'Title', initialValue: 'HEADS UP'),
              body: context.knobs.string(
                label: 'Body',
                initialValue: 'Something the user should know about.',
              ),
              icon: Icons.info_outline,
              primaryLabel: 'Primary',
              onPrimary: () {},
              secondaryLabel: 'Secondary',
              onSecondary: () {},
            ),
          ),
        ),
      ],
    ),
    wb.WidgetbookComponent(
      name: 'SuiteBadge',
      useCases: [
        wb.WidgetbookUseCase(
          name: 'Tones',
          builder: (context) {
            final colors = SuiteColors.of(context);
            return _top(
              Wrap(
                spacing: Tokens.space4,
                runSpacing: Tokens.space4,
                children: [
                  SuiteBadge(label: 'POSITIVE', color: colors.gain),
                  SuiteBadge(label: 'MIXED', color: colors.warning),
                  SuiteBadge(label: 'NEGATIVE', color: colors.loss),
                  SuiteBadge(
                    label: 'LIVE',
                    leading: SuiteStatusDot(color: colors.gain),
                  ),
                ],
              ),
            );
          },
        ),
      ],
    ),
    wb.WidgetbookComponent(
      name: 'SuiteNotice',
      useCases: [
        wb.WidgetbookUseCase(
          name: 'Warning',
          builder: (context) => _top(
            SuiteNotice(
              text: context.knobs.string(
                label: 'Text',
                initialValue: 'Prices are unavailable right now, so values are missing.',
              ),
            ),
          ),
        ),
      ],
    ),
    wb.WidgetbookComponent(
      name: 'SuiteCodeBlock',
      useCases: [
        wb.WidgetbookUseCase(
          name: 'Commands',
          builder: (context) =>
              _top(const SuiteCodeBlock('cd backend/src/CrippledToe.Api\ndotnet run')),
        ),
      ],
    ),
  ],
);

Widget _top(Widget child) => SingleChildScrollView(
  padding: const EdgeInsets.all(Tokens.space55),
  child: Center(
    child: ConstrainedBox(constraints: const BoxConstraints(maxWidth: 430), child: child),
  ),
);
