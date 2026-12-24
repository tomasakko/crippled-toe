import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:material_ui/material_ui.dart';
import 'package:suite_ui/suite_ui.dart';

import '../../picks/presentation/picks_providers.dart';
import 'widgets/guide_sheet.dart';

/// Opens the tour of the app: what each tab is for.
Future<void> showAppGuide(BuildContext context) =>
    showSuiteSheet<void>(context: context, builder: (_) => const AppGuide());

class AppGuide extends ConsumerStatefulWidget {
  const AppGuide({super.key});

  @override
  ConsumerState<AppGuide> createState() => _AppGuideState();
}

class _AppGuideState extends ConsumerState<AppGuide> {
  var _step = 0;

  static const _welcome = GuideStep(
    icon: Icons.waving_hand_outlined,
    title: 'Welcome!',
    body:
        'Crippled Toe keeps your coins, their news and your price alerts in one place. '
        'This short tour shows what each screen is for.\n\n'
        'The app only looks. It can never buy, sell or move your coins.',
  );
  static const _portfolio = GuideStep(
    icon: Icons.donut_large,
    title: 'Portfolio: what you own',
    body:
        'Connect your exchange here, and you see all your coins, what they are worth now and '
        'whether they went up or down.\n\n'
        'Tap a coin for its price chart, or its news button for the latest news and a short summary.',
  );
  static const _picks = GuideStep(
    icon: Icons.auto_awesome,
    title: 'Picks: ideas that fit your budget',
    body:
        'You set your own money rules, such as a budget per month. Picks then suggests which coins '
        'to look at and how much would fit, with the reasons for and against.\n\n'
        'These are ideas, not financial advice. You decide.',
  );
  static const _alerts = GuideStep(
    icon: Icons.notifications,
    title: 'Alerts: a nudge at your price',
    body:
        'Choose a coin and a price, and the app tells you when the coin gets there, so you '
        "don't have to keep checking.\n\n"
        'The first time you open Alerts, a short guide helps you make one.',
  );
  static const _settings = GuideStep(
    icon: Icons.tune,
    title: 'Settings: your connections',
    body:
        'Sign in to your backend here, and manage your exchanges and wallets.\n\n'
        'You can also open this tour and the alerts guide again from here.',
  );

  @override
  Widget build(BuildContext context) {
    final steps = [
      _welcome,
      _portfolio,
      if (ref.watch(recommendationsEnabledProvider)) _picks,
      _alerts,
      _settings,
    ];
    return GuideSheet(
      title: 'QUICK TOUR',
      steps: steps,
      // The backend can still switch picks off while the tour is open.
      step: _step.clamp(0, steps.length - 1),
      onStep: (step) => setState(() => _step = step),
    );
  }
}
