import 'package:material_ui/material_ui.dart';
import 'package:suite_ui/suite_ui.dart';

import '../api/backend_client.dart';

/// Something couldn't be loaded: why, what to try, and "Try again".
class LoadErrorPanel extends StatelessWidget {
  const LoadErrorPanel({
    super.key,
    required this.title,
    required this.error,
    required this.onRetry,
  });

  final String title;
  final Object error;
  final VoidCallback onRetry;

  @override
  Widget build(BuildContext context) => SuiteMessagePanel(
    icon: Icons.cloud_off,
    iconColor: SuiteColors.of(context).warning,
    title: title,
    body: switch (error) {
      BackendUnavailableException(:final message, hint: final hint?) => '$message\n$hint',
      BackendUnavailableException(:final message) => message,
      _ => 'Something went wrong: $error',
    },
    primaryLabel: 'Try again',
    onPrimary: onRetry,
  );
}
