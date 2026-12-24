import 'package:material_ui/material_ui.dart';
import 'package:suite_ui/suite_ui.dart';

import '../../../core/config/app_config.dart';
import '../../guide/presentation/widgets/guide_sheet.dart';
import '../domain/price_alert.dart';
import 'alert_listener.dart';
import 'widgets/create_alert_form.dart';
import 'widgets/push_notice.dart';

/// Opens the alerts guide: what an alert is, and making the first one.
Future<void> showAlertsGuide(BuildContext context) =>
    showSuiteSheet<void>(context: context, builder: (_) => const AlertsGuide());

class AlertsGuide extends StatefulWidget {
  const AlertsGuide({super.key});

  @override
  State<AlertsGuide> createState() => _AlertsGuideState();
}

class _AlertsGuideState extends State<AlertsGuide> {
  var _step = 0;
  var _hasMadeAlert = false;

  void _go(int step) => setState(() => _step = step);

  List<GuideStep> get _steps => [
    const GuideStep(
      icon: Icons.notifications_none,
      title: 'What is a price alert?',
      body:
          'Coin prices move day and night. With an alert you say: "tell me when this coin reaches '
          'this price." The app watches the price for you, so you don\'t have to keep checking.\n\n'
          'When it gets there, you see a message like this:',
      extra: _ExampleMessage(),
    ),
    const GuideStep(
      icon: Icons.swap_vert,
      title: 'Above or below',
      body:
          '▲ Above warns you when the price rises to your number. Useful if you want to know that '
          'a coin is doing well.\n\n'
          '▼ Below warns you when the price drops to your number. Useful if you are waiting for a '
          'lower price, or want to know that a coin is falling.\n\n'
          'An alert is only a message. It never buys or sells anything.',
    ),
    GuideStep(
      icon: Icons.add_alert_outlined,
      title: 'Try it: make an alert',
      body:
          'Pick a coin, choose above or below, and type a price. Under the price field you see what '
          'the coin costs now. You can delete the alert at any time.',
      extra: CreateAlertForm(
        onCreated: () {
          _hasMadeAlert = true;
          _go(_lastStep);
        },
      ),
      isOptional: true,
    ),
    GuideStep(
      icon: Icons.check_circle_outline,
      title: _hasMadeAlert ? 'Your alert is on' : 'What happens next',
      body:
          'Your backend checks the prices every few seconds, for as long as it is running.\n\n'
          'An alert goes off once. It then moves to Triggered and switches itself off. Switch it on '
          'to use it again.\n\n'
          'To delete an alert, swipe it to the left.',
      extra: AppConfig.demoData ? null : const PushNotice(),
    ),
  ];

  static const _lastStep = 3;

  @override
  Widget build(BuildContext context) =>
      GuideSheet(title: 'HOW ALERTS WORK', steps: _steps, step: _step, onStep: _go);
}

/// The message a fired alert gives, with made-up prices.
class _ExampleMessage extends StatelessWidget {
  const _ExampleMessage();

  static final _firedAt = DateTime(2026, 12, 24);
  static final _example = PriceAlert(
    id: 'example',
    symbol: 'SOL',
    direction: AlertDirection.above,
    targetEur: 160,
    isEnabled: false,
    createdAt: _firedAt,
    triggeredAt: _firedAt,
    triggeredPriceEur: 161.5,
  );

  @override
  Widget build(BuildContext context) => SuitePanel(child: FiredAlertNotice(alert: _example));
}
