import 'package:material_ui/material_ui.dart';
import 'package:suite_ui/suite_ui.dart';

import '../../domain/exchange_setup.dart';

/// Connect an exchange from inside the app: how to make a key that can only
/// read, then fields for the key and secret. [onConnect] sends them to the backend and
/// throws with a message for the user when they're refused.
class ConnectExchangePanel extends StatefulWidget {
  const ConnectExchangePanel({
    super.key,
    required this.exchange,
    required this.onConnect,
    this.isReplacing = false,
    this.onCancel,
  });

  final ExchangeSetup exchange;

  final Future<void> Function(String apiKey, String apiSecret) onConnect;

  /// Asks for a new key in place of one that stopped working, without the steps for making one.
  final bool isReplacing;

  /// Closes the form; null hides the button.
  final VoidCallback? onCancel;

  @override
  State<ConnectExchangePanel> createState() => _ConnectExchangePanelState();
}

class _ConnectExchangePanelState extends State<ConnectExchangePanel> {
  final _apiKey = TextEditingController();
  final _apiSecret = TextEditingController();
  bool _busy = false;
  bool _showSecret = false;
  String? _error;

  bool get _canSubmit =>
      !_busy && _apiKey.text.trim().isNotEmpty && _apiSecret.text.trim().isNotEmpty;

  @override
  void dispose() {
    _apiKey.dispose();
    _apiSecret.dispose();
    super.dispose();
  }

  Future<void> _connect() async {
    if (!_canSubmit) return;
    setState(() {
      _busy = true;
      _error = null;
    });
    try {
      await widget.onConnect(_apiKey.text.trim(), _apiSecret.text.trim());
      if (mounted) _apiSecret.clear();
    } on Exception catch (e) {
      _error = e.toString();
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  @override
  Widget build(BuildContext context) {
    final colors = SuiteColors.of(context);
    final text = Theme.of(context).textTheme;
    final exchange = widget.exchange;
    final onCancel = widget.onCancel;
    return SuiteMessagePanel(
      key: Key('connect-${exchange.id}'),
      icon: Icons.link,
      title: widget.isReplacing ? 'ENTER A NEW KEY' : 'CONNECT ${exchange.name.toUpperCase()}',
      body:
          'Crippled Toe reads your balance with an API key that can only read. '
          "Such a key can't trade or withdraw.",
      primaryLabel: _busy ? 'Checking the key…' : 'Connect',
      onPrimary: _canSubmit ? _connect : null,
      secondaryLabel: onCancel == null ? null : 'Cancel',
      onSecondary: _busy ? null : onCancel,
      children: [
        const SizedBox(height: Tokens.space6),
        if (!widget.isReplacing)
          for (final (i, step) in exchange.steps.indexed)
            Padding(
              padding: const EdgeInsets.only(bottom: Tokens.space4),
              child: Row(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  SizedBox(
                    width: Tokens.sizeListMarker,
                    child: Text(
                      '${i + 1}.',
                      style: text.bodyMedium?.copyWith(
                        color: colors.accent,
                        fontWeight: Tokens.fontWeightBold,
                      ),
                    ),
                  ),
                  Expanded(child: Text(step, style: text.bodyMedium)),
                ],
              ),
            ),
        const SizedBox(height: Tokens.space4),
        TextField(
          key: Key('${exchange.id}-api-key'),
          controller: _apiKey,
          enabled: !_busy,
          autocorrect: false,
          enableSuggestions: false,
          decoration: InputDecoration(labelText: exchange.keyLabel),
          onChanged: (_) => setState(() {}),
        ),
        const SizedBox(height: Tokens.space5),
        TextField(
          key: Key('${exchange.id}-api-secret'),
          controller: _apiSecret,
          enabled: !_busy,
          obscureText: !_showSecret,
          autocorrect: false,
          enableSuggestions: false,
          decoration: InputDecoration(
            labelText: exchange.secretLabel,
            errorText: _error,
            errorMaxLines: 4,
            suffixIcon: IconButton(
              tooltip: _showSecret ? 'Hide secret' : 'Show secret',
              icon: Icon(_showSecret ? Icons.visibility_off : Icons.visibility),
              onPressed: () => setState(() => _showSecret = !_showSecret),
            ),
          ),
          onChanged: (_) => setState(() {}),
          onSubmitted: (_) => _connect(),
        ),
        const SizedBox(height: Tokens.space5),
        Text(
          '${exchange.name} checks the key first. The backend then stores it encrypted '
          'on its own computer; the app never keeps it.',
          style: text.bodySmall,
        ),
      ],
    );
  }
}
