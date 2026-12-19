import 'package:crippled_toe/core/theme/tokens/tokens.dart';
import 'package:crippled_toe/core/widgets/cyber_panel.dart';
import 'package:material_ui/material_ui.dart';
import 'package:widgetbook/widgetbook.dart' as wb;

/// Shared building blocks from `lib/core/widgets`.
final coreFolder = wb.WidgetbookFolder(
  name: 'Core',
  children: [
    wb.WidgetbookComponent(
      name: 'CyberPanel',
      useCases: [
        wb.WidgetbookUseCase(
          name: 'Default',
          builder: (context) => _top(
            CyberPanel(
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
            CyberPanel(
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
  ],
);

Widget _top(Widget child) => SingleChildScrollView(
  padding: const EdgeInsets.all(Tokens.space55),
  child: Center(
    child: ConstrainedBox(constraints: const BoxConstraints(maxWidth: 430), child: child),
  ),
);
