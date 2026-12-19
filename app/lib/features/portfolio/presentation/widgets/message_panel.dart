import 'package:flutter/services.dart';
import 'package:material_ui/material_ui.dart';

import '../../../../core/format/money.dart';
import '../../../../core/theme/app_colors.dart';
import '../../../../core/theme/tokens/tokens.dart';
import '../../../../core/widgets/cyber_panel.dart';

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
    final colors = AppColors.of(context);
    final text = Theme.of(context).textTheme;
    return CyberPanel(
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

/// No API key yet: how to make a view-only key and where to put it.
class ConnectBitvavoPanel extends StatelessWidget {
  const ConnectBitvavoPanel({super.key, this.onCheckAgain});

  final VoidCallback? onCheckAgain;

  static const _steps = [
    'On bitvavo.com, turn on two-factor login if it isn\'t on, then open Settings › API › Add new API key.',
    'Name it "Crippled Toe" and tick View access only. Leave Trade and Withdraw off.',
    'Confirm with your 2FA code and copy the key and the secret. The secret is shown only once.',
    'Store both in the backend on this computer (a terminal in the repo folder):',
    'Restart the backend, then tap Check again.',
  ];

  static const commands =
      'cd backend/src/CrippledToe.Api\n'
      'dotnet user-secrets set "Exchanges:Bitvavo:ApiKey" "<your key>"\n'
      'dotnet user-secrets set "Exchanges:Bitvavo:ApiSecret" "<your secret>"';

  @override
  Widget build(BuildContext context) {
    final colors = AppColors.of(context);
    final text = Theme.of(context).textTheme;
    return MessagePanel(
      key: const Key('connect-bitvavo'),
      icon: Icons.link,
      title: 'CONNECT BITVAVO',
      body:
          'Crippled Toe reads your balance with a view-only API key. A view-only '
          "key can't trade or withdraw, and it stays in the backend, never in the app.",
      primaryLabel: 'Check again',
      onPrimary: onCheckAgain,
      children: [
        const SizedBox(height: Tokens.space6),
        for (final (i, step) in _steps.indexed) ...[
          Padding(
            padding: const EdgeInsets.only(bottom: Tokens.space4),
            child: Row(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                SizedBox(
                  width: 22,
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
          if (i == 3) const _CommandBox(commands),
        ],
      ],
    );
  }
}

class _CommandBox extends StatelessWidget {
  const _CommandBox(this.commands);

  final String commands;

  @override
  Widget build(BuildContext context) {
    final colors = AppColors.of(context);
    return Padding(
      padding: const EdgeInsets.only(left: 22, bottom: Tokens.space5),
      child: DecoratedBox(
        decoration: BoxDecoration(
          color: colors.field,
          border: Border.fromBorderSide(Tokens.borderHairline),
        ),
        child: Row(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Expanded(
              child: Padding(
                padding: const EdgeInsets.all(Tokens.space5),
                child: SelectableText(
                  commands,
                  style: TextStyle(
                    fontFamily: 'monospace',
                    fontSize: Tokens.fontSizeSm,
                    height: 1.5,
                    color: colors.fieldText,
                  ),
                ),
              ),
            ),
            IconButton(
              tooltip: 'Copy commands',
              icon: const Icon(Icons.copy, size: 18),
              onPressed: () => Clipboard.setData(ClipboardData(text: commands)),
            ),
          ],
        ),
      ),
    );
  }
}
