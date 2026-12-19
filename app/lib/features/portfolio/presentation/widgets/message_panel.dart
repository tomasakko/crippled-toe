import 'package:material_ui/material_ui.dart';
import 'package:suite_ui/suite_ui.dart';

import '../../../../core/format/money.dart';

/// A panel with a heading, some text and up to two buttons. The base for the
/// portfolio's empty, not-connected and error states.
class MessagePanel extends StatelessWidget {
  const MessagePanel({
    super.key,
    required this.title,
    required this.body,
    this.icon,
    this.iconColor,
    this.children = const [],
    this.primaryLabel,
    this.onPrimary,
    this.secondaryLabel,
    this.onSecondary,
  });

  final String title;
  final String body;
  final IconData? icon;
  final Color? iconColor;

  /// Extra content between the text and the buttons.
  final List<Widget> children;
  final String? primaryLabel;
  final VoidCallback? onPrimary;
  final String? secondaryLabel;
  final VoidCallback? onSecondary;

  @override
  Widget build(BuildContext context) {
    final colors = SuiteColors.of(context);
    final text = Theme.of(context).textTheme;
    return SuitePanel(
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Row(
            children: [
              if (icon != null) ...[
                Icon(icon, color: iconColor ?? colors.accent, size: 22),
                const SizedBox(width: Tokens.space4),
              ],
              Expanded(
                child: Text(
                  title,
                  style: text.headlineSmall?.copyWith(
                    fontSize: Tokens.fontSizeLg,
                    color: colors.accent,
                  ),
                ),
              ),
            ],
          ),
          const SizedBox(height: Tokens.space4),
          Text(body, style: text.bodyMedium?.copyWith(color: colors.textSecondary, height: 1.45)),
          ...children,
          if (primaryLabel != null || secondaryLabel != null) ...[
            const SizedBox(height: Tokens.space6),
            Wrap(
              spacing: Tokens.space4,
              runSpacing: Tokens.space4,
              children: [
                if (primaryLabel != null)
                  FilledButton(onPressed: onPrimary, child: Text(primaryLabel!)),
                if (secondaryLabel != null)
                  OutlinedButton(onPressed: onSecondary, child: Text(secondaryLabel!)),
              ],
            ),
          ],
        ],
      ),
    );
  }
}

/// Bitvavo is connected but holds nothing yet, or only euros.
class EmptyWalletPanel extends StatelessWidget {
  const EmptyWalletPanel({super.key, this.cashEur = 0, this.onFindStart});

  final double cashEur;

  /// Opens Picks, where "Start with" suggests first coins within the budget.
  final VoidCallback? onFindStart;

  @override
  Widget build(BuildContext context) {
    final hasCash = cashEur > 0;
    return MessagePanel(
      key: const Key('empty-wallet'),
      icon: Icons.account_balance_wallet_outlined,
      title: hasCash ? '${formatEur(cashEur)} READY TO INVEST' : 'YOUR WALLET IS EMPTY',
      body: hasCash
          ? "Your euros are on Bitvavo, but you haven't bought any coins yet. "
                'Once you do, they show up here with their value and how they move.'
          : "Bitvavo is connected, but there's nothing in your account yet. "
                'Deposit euros or buy your first coin on Bitvavo, then pull down to refresh.',
      primaryLabel: 'See where to start',
      onPrimary: onFindStart,
    );
  }
}

/// Connect Bitvavo from inside the app: how to make a view-only key, then
/// fields for the key and secret. [onConnect] sends them to the backend and
/// throws with a message for the user when they're refused.
class ConnectBitvavoPanel extends StatefulWidget {
  const ConnectBitvavoPanel({
    super.key,
    required this.onConnect,
    this.title = 'CONNECT BITVAVO',
    this.showSteps = true,
  });

  final Future<void> Function(String apiKey, String apiSecret) onConnect;
  final String title;

  /// The steps for making a key on bitvavo.com. Off when replacing a key.
  final bool showSteps;

  /// The exchange id the backend uses for Bitvavo.
  static const exchangeId = 'bitvavo';

  static const _steps = [
    "On bitvavo.com, turn on two-factor login if it isn't on, then open Settings › API › Add new API key.",
    'Name it "Crippled Toe" and tick View access only. Leave Trade and Withdraw off.',
    'Confirm with your 2FA code, then copy the key and the secret below. The secret is shown only once.',
  ];

  @override
  State<ConnectBitvavoPanel> createState() => _ConnectBitvavoPanelState();
}

class _ConnectBitvavoPanelState extends State<ConnectBitvavoPanel> {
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
    return MessagePanel(
      key: const Key('connect-bitvavo'),
      icon: Icons.link,
      title: widget.title,
      body:
          'Crippled Toe reads your balance with a view-only API key. A view-only '
          "key can't trade or withdraw.",
      primaryLabel: _busy ? 'Checking the key…' : 'Connect',
      onPrimary: _canSubmit ? _connect : null,
      children: [
        const SizedBox(height: Tokens.space6),
        if (widget.showSteps)
          for (final (i, step) in ConnectBitvavoPanel._steps.indexed)
            Padding(
              padding: const EdgeInsets.only(bottom: Tokens.space4),
              child: Row(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  SizedBox(
                    width: Tokens.space55 + Tokens.space1,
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
          key: const Key('bitvavo-api-key'),
          controller: _apiKey,
          enabled: !_busy,
          autocorrect: false,
          enableSuggestions: false,
          decoration: const InputDecoration(labelText: 'API key'),
          onChanged: (_) => setState(() {}),
        ),
        const SizedBox(height: Tokens.space5),
        TextField(
          key: const Key('bitvavo-api-secret'),
          controller: _apiSecret,
          enabled: !_busy,
          obscureText: !_showSecret,
          autocorrect: false,
          enableSuggestions: false,
          decoration: InputDecoration(
            labelText: 'API secret',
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
          'Bitvavo checks the key first. The backend then stores it encrypted on this '
          'computer; the app never keeps it.',
          style: text.bodySmall,
        ),
      ],
    );
  }
}
