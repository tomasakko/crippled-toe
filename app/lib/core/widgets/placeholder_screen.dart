import 'package:material_ui/material_ui.dart';

import '../theme/tokens/tokens.dart';
import 'cyber_panel.dart';

/// Stand-in for a tab whose feature comes in a later phase.
class PlaceholderScreen extends StatelessWidget {
  const PlaceholderScreen({super.key, required this.title, required this.comingIn});

  final String title;

  /// e.g. "Phase 6: price alerts with push notifications".
  final String comingIn;

  @override
  Widget build(BuildContext context) {
    final text = Theme.of(context).textTheme;
    return Scaffold(
      appBar: AppBar(title: Text(title.toUpperCase())),
      body: Padding(
        padding: const EdgeInsets.all(Tokens.space6),
        child: Align(
          alignment: Alignment.topCenter,
          child: CyberPanel(
            child: SizedBox(
              width: double.infinity,
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Text('COMING SOON', style: text.labelSmall),
                  const SizedBox(height: Tokens.space2),
                  Text(comingIn, style: text.bodyLarge),
                ],
              ),
            ),
          ),
        ),
      ),
    );
  }
}
