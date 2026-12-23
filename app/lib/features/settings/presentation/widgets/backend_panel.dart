import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:material_ui/material_ui.dart';
import 'package:suite_ui/suite_ui.dart';

import '../../../../core/api/backend_providers.dart';
import '../../../../core/widgets/section_heading.dart';
import '../../../alerts/data/push_registration.dart';
import '../../../alerts/presentation/alerts_providers.dart';
import '../settings_providers.dart';

/// Server address and sign-in. Needed once the backend has a password, e.g. on a phone or the web version.
class BackendPanel extends ConsumerStatefulWidget {
  const BackendPanel({super.key});

  @override
  ConsumerState<BackendPanel> createState() => _BackendPanelState();
}

class _BackendPanelState extends ConsumerState<BackendPanel> {
  late final _url = TextEditingController(
    text: ref.read(backendSettingsProvider).baseUrl.toString(),
  );
  final _password = TextEditingController();
  var _isBusy = false;
  String? _error;

  @override
  void dispose() {
    _url.dispose();
    _password.dispose();
    super.dispose();
  }

  Future<void> _run(Future<void> Function() action) async {
    setState(() {
      _isBusy = true;
      _error = null;
    });
    try {
      await action();
      if (!mounted) return;
      _password.clear();
      ref.invalidate(authStatusProvider);
    } on Object catch (e) {
      _error = e is LoginException ? e.message : '$e';
    } finally {
      if (mounted) setState(() => _isBusy = false);
    }
  }

  Future<void> _saveUrl() => _run(_applyUrl);

  /// Also uses the address in the field, so filling in both and signing in is enough.
  Future<void> _signIn() => _run(() async {
    await _applyUrl();
    await ref.read(backendSettingsProvider.notifier).signIn(_password.text);
  });

  Future<void> _applyUrl() async {
    final url = Uri.tryParse(_url.text.trim());
    if (url == null || !(url.isScheme('http') || url.isScheme('https')) || url.host.isEmpty) {
      throw const LoginException('Enter an address like http://192.168.1.20:5080.');
    }
    await ref.read(backendSettingsProvider.notifier).setBaseUrl(url);
  }

  Future<void> _signOut() => _run(() async {
    await unregisterFromPush(ref.read(backendClientProvider), ref.read(webPushProvider));
    await ref.read(backendSettingsProvider.notifier).signOut();
  });

  @override
  Widget build(BuildContext context) {
    final text = Theme.of(context).textTheme;
    final settings = ref.watch(backendSettingsProvider);
    final status = ref.watch(authStatusProvider);
    final error = _error;

    final statusText = switch (status) {
      AsyncValue(value: AuthStatus(isSignedIn: true, hasPassword: false)) =>
        'Setup mode: no password yet, so only this computer can use the backend.',
      AsyncValue(value: AuthStatus(isSignedIn: true)) => 'Signed in.',
      AsyncValue(value: AuthStatus(hasPassword: false)) =>
        'The backend has no password yet. Set one on the computer that runs it.',
      AsyncValue(value: AuthStatus()) => 'Not signed in.',
      AsyncValue(:final error?) => '$error',
      _ => 'Checking…',
    };
    final isUnreachable = status.hasError;
    // Also when unreachable: a phone starts without the right address, and hiding sign-in then confuses.
    final needsLogin = switch (status) {
      AsyncValue(hasError: true) => !settings.isSignedIn,
      AsyncValue(value: AuthStatus(hasPassword: true, isSignedIn: false)) => true,
      _ => false,
    };

    return SuitePanel(
      padding: const EdgeInsets.all(Tokens.space55),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          const SectionHeading('BACKEND'),
          const SizedBox(height: Tokens.space3),
          Text(statusText, key: const Key('auth-status'), style: text.bodyMedium),
          const SizedBox(height: Tokens.space5),
          TextField(
            key: const Key('backend-url'),
            controller: _url,
            keyboardType: TextInputType.url,
            decoration: InputDecoration(
              labelText: 'Server address',
              helperText: isUnreachable
                  ? 'On a phone: the address that start-phone.bat shows on your PC.'
                  : null,
              helperMaxLines: 2,
            ),
            onSubmitted: (_) => _saveUrl(),
          ),
          const SizedBox(height: Tokens.space3),
          OutlinedButton(
            onPressed: _isBusy ? null : _saveUrl,
            child: const Text('Use this address'),
          ),
          if (needsLogin) ...[
            const SizedBox(height: Tokens.space5),
            TextField(
              key: const Key('backend-password'),
              controller: _password,
              obscureText: true,
              autocorrect: false,
              enableSuggestions: false,
              decoration: const InputDecoration(labelText: 'Backend password'),
              onSubmitted: (_) => _signIn(),
            ),
            const SizedBox(height: Tokens.space3),
            FilledButton(
              key: const Key('sign-in'),
              onPressed: _isBusy ? null : _signIn,
              child: const Text('Sign in'),
            ),
          ],
          if (settings.isSignedIn) ...[
            const SizedBox(height: Tokens.space5),
            OutlinedButton(
              key: const Key('sign-out'),
              onPressed: _isBusy ? null : _signOut,
              child: const Text('Sign out on this device'),
            ),
          ],
          if (error != null) ...[const SizedBox(height: Tokens.space4), SuiteNotice(text: error)],
        ],
      ),
    );
  }
}
