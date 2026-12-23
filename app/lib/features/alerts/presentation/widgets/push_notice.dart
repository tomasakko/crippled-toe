import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:material_ui/material_ui.dart';
import 'package:suite_ui/suite_ui.dart';

import '../../domain/push_status.dart';
import '../alerts_providers.dart';

/// Says how to get alerts while the app is closed; nothing once that works.
class PushNotice extends ConsumerWidget {
  const PushNotice({super.key});

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final status = ref.watch(pushRegistrationProvider).value;
    final text = switch (status) {
      null || PushStatus.on => null,
      PushStatus.needsPermission => 'Get your alerts on this device, also when the app is closed.',
      PushStatus.blocked => "Notifications are blocked for this app. Allow them in this device's settings, then open the app again.",
      PushStatus.needsHomeScreen =>
        'To get alerts when the app is closed, put it on your Home Screen: tap Share in Safari, then '
            'Add to Home Screen, and open it from there.',
      PushStatus.failed =>
        "Notifications couldn't be turned on. Check your connection and try again.",
      PushStatus.unavailable =>
        'Alerts show here and in the open app. Push to your phone comes once Firebase is set up '
            '(see backend/README.md, "Push on Android").',
    };
    if (text == null) return const SizedBox.shrink();

    return Padding(
      padding: const EdgeInsets.only(top: Tokens.space4),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          SuiteNotice(icon: Icons.notifications_off_outlined, text: text),
          if (status == PushStatus.needsPermission || status == PushStatus.failed) ...[
            const SizedBox(height: Tokens.space3),
            OutlinedButton(
              key: const Key('turn-on-push'),
              onPressed: () => _turnOn(ref),
              child: const Text('Turn on notifications'),
            ),
          ],
        ],
      ),
    );
  }

  Future<void> _turnOn(WidgetRef ref) async {
    await ref.read(webPushProvider).askPermission();
    ref.invalidate(pushRegistrationProvider);
  }
}
