import 'package:crippled_toe/features/alerts/data/sample_alerts.dart';
import 'package:crippled_toe/features/alerts/presentation/widgets/alert_tile.dart';
import 'package:crippled_toe/features/alerts/presentation/widgets/new_alert_form.dart';
import 'package:material_ui/material_ui.dart';
import 'package:suite_ui/suite_ui.dart';
import 'package:widgetbook/widgetbook.dart' as wb;

/// The alerts screen's own widgets, with sample alerts.
final alertsFolder = wb.WidgetbookFolder(
  name: 'Alerts',
  children: [
    wb.WidgetbookComponent(
      name: 'AlertTile',
      useCases: [
        wb.WidgetbookUseCase(
          name: 'Armed',
          builder: (context) => _padded(
            AlertTile(
              alert: SampleAlertsRepository.sampleAlerts.first,
              nowEur: context.knobs.double.input(label: 'SOL now (€)', initialValue: 147.06),
              onSwitch: (_) {},
              onDelete: () async {},
            ),
          ),
        ),
        wb.WidgetbookUseCase(
          name: 'Triggered',
          builder: (context) => _padded(
            AlertTile(
              alert: SampleAlertsRepository.sampleAlerts.last,
              nowEur: 0.43,
              onSwitch: (_) {},
              onDelete: () async {},
            ),
          ),
        ),
      ],
    ),
    wb.WidgetbookComponent(
      name: 'NewAlertForm',
      useCases: [
        wb.WidgetbookUseCase(
          name: 'Default',
          builder: (context) => _padded(
            NewAlertForm(
              coins: const ['BTC', 'ETH', 'SOL', 'ADA', 'XRP', 'KAS'],
              prices: const {
                'BTC': 83250,
                'ETH': 3096.77,
                'SOL': 147.06,
                'ADA': 0.404,
                'XRP': 2.19,
              },
              onSave: (_, _, _) async {},
            ),
          ),
        ),
      ],
    ),
  ],
);

Widget _padded(Widget child) =>
    SingleChildScrollView(padding: const EdgeInsets.all(Tokens.space55), child: child);
