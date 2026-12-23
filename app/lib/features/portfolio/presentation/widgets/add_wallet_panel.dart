import 'package:material_ui/material_ui.dart';
import 'package:suite_ui/suite_ui.dart';

import '../../domain/wallet_address.dart';

/// Follow the coins on a public address, e.g. of a hardware wallet. [onAdd] sends it to the
/// backend and throws with a message for the user when it's refused.
class AddWalletPanel extends StatefulWidget {
  const AddWalletPanel({super.key, required this.onAdd, this.onCancel});

  final Future<void> Function(String address, String name) onAdd;

  /// Closes the form; null hides the button.
  final VoidCallback? onCancel;

  @override
  State<AddWalletPanel> createState() => _AddWalletPanelState();
}

class _AddWalletPanelState extends State<AddWalletPanel> {
  final _address = TextEditingController();
  final _name = TextEditingController();
  bool _busy = false;
  String? _error;

  /// The longest name the backend keeps.
  static const _maxNameLength = 40;

  bool get _canSubmit => !_busy && _address.text.trim().isNotEmpty;

  @override
  void dispose() {
    _address.dispose();
    _name.dispose();
    super.dispose();
  }

  Future<void> _add() async {
    if (!_canSubmit) return;
    final problem = walletAddressProblem(_address.text);
    setState(() {
      _busy = problem == null;
      _error = problem;
    });
    if (problem != null) {
      // Don't leave what may be a secret on the screen.
      _address.clear();
      return;
    }
    try {
      await widget.onAdd(_address.text.trim(), _name.text.trim());
    } on Exception catch (e) {
      _error = e.toString();
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  @override
  Widget build(BuildContext context) {
    final onCancel = widget.onCancel;
    return SuiteMessagePanel(
      key: const Key('add-wallet'),
      icon: Icons.account_balance_wallet_outlined,
      title: 'ADD YOUR OWN WALLET',
      body:
          'Follow the coins in a wallet you hold yourself, like a Ledger. Enter its public Bitcoin, '
          "Ethereum or Kaspa address: the one you share to receive coins. It can't be used to move them.",
      primaryLabel: _busy ? 'Reading the balance…' : 'Add',
      onPrimary: _canSubmit ? _add : null,
      secondaryLabel: onCancel == null ? null : 'Cancel',
      onSecondary: _busy ? null : onCancel,
      children: [
        const SizedBox(height: Tokens.space6),
        TextField(
          key: const Key('wallet-address'),
          controller: _address,
          enabled: !_busy,
          autocorrect: false,
          enableSuggestions: false,
          decoration: InputDecoration(
            labelText: 'Public address',
            errorText: _error,
            errorMaxLines: 5,
          ),
          onChanged: (_) => setState(() => _error = null),
        ),
        const SizedBox(height: Tokens.space5),
        TextField(
          key: const Key('wallet-name'),
          controller: _name,
          enabled: !_busy,
          maxLength: _maxNameLength,
          decoration: const InputDecoration(labelText: 'Name (optional)', counterText: ''),
          onSubmitted: (_) => _add(),
        ),
        const SizedBox(height: Tokens.space5),
        Text(
          'The backend looks the balance up at free public services (mempool.space or Blockstream, '
          'PublicNode or dRPC, kaspa.org), so they see this address. Tokens and staked ETH are not '
          'counted. Bitcoin wallets often use several addresses: add each one that holds coins.',
          style: Theme.of(context).textTheme.bodySmall,
        ),
      ],
    );
  }
}
