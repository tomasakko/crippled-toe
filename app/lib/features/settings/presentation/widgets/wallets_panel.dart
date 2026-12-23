import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:material_ui/material_ui.dart';
import 'package:suite_ui/suite_ui.dart';

import '../../../../core/format/money.dart';
import '../../../../core/widgets/section_heading.dart';
import '../../../portfolio/domain/wallet_address.dart';
import '../../../portfolio/presentation/portfolio_providers.dart';
import '../../../portfolio/presentation/widgets/add_wallet_panel.dart';

/// The public addresses that count towards the portfolio, with a way to add and remove them.
/// Hidden while they can't be read; the backend panel below then says what's wrong.
class WalletsPanel extends ConsumerStatefulWidget {
  const WalletsPanel({super.key});

  @override
  ConsumerState<WalletsPanel> createState() => _WalletsPanelState();
}

class _WalletsPanelState extends ConsumerState<WalletsPanel> {
  bool _isAdding = false;
  String? _error;

  void _showForm(bool isShown) {
    if (mounted) setState(() => _isAdding = isShown);
  }

  Future<void> _add(String address, String name) async {
    await ref.read(walletChangesProvider).add(address, name);
    _showForm(false);
  }

  Future<void> _remove(WalletAddress wallet) async {
    String? error;
    try {
      await ref.read(walletChangesProvider).remove(wallet.id);
    } on Exception catch (e) {
      error = '$e';
    }
    if (mounted) setState(() => _error = error);
  }

  @override
  Widget build(BuildContext context) {
    final wallets = ref.watch(walletAddressesProvider).value;
    if (wallets == null) return const SizedBox.shrink();

    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        SuitePanel(
          padding: const EdgeInsets.all(Tokens.space55),
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.stretch,
            children: [
              const SectionHeading('YOUR OWN WALLETS'),
              const SizedBox(height: Tokens.space4),
              if (wallets.isEmpty)
                Text(
                  'Coins you keep outside an exchange can count too.',
                  style: Theme.of(context).textTheme.bodyMedium,
                ),
              for (final wallet in wallets)
                _WalletRow(wallet: wallet, onRemove: () => _remove(wallet)),
              if (_error case final error?) ...[
                const SizedBox(height: Tokens.space4),
                SuiteNotice(text: error),
              ],
              if (!_isAdding) ...[
                const SizedBox(height: Tokens.space4),
                OutlinedButton(
                  key: const Key('add-wallet-button'),
                  onPressed: () => _showForm(true),
                  child: const Text('Add an address'),
                ),
              ],
            ],
          ),
        ),
        const SizedBox(height: Tokens.space5),
        if (_isAdding) ...[
          AddWalletPanel(onAdd: _add, onCancel: () => _showForm(false)),
          const SizedBox(height: Tokens.space5),
        ],
      ],
    );
  }
}

class _WalletRow extends StatelessWidget {
  const _WalletRow({required this.wallet, required this.onRemove});

  final WalletAddress wallet;
  final VoidCallback onRemove;

  @override
  Widget build(BuildContext context) {
    final text = Theme.of(context).textTheme;
    final amount = wallet.amount;
    final label = wallet.name.isEmpty ? '${wallet.symbol} address' : wallet.name;
    return Row(
      children: [
        Expanded(
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Text(label, style: text.bodyMedium, overflow: TextOverflow.ellipsis),
              Text(
                '${amount == null ? "couldn't be read" : formatAmount(amount, wallet.symbol)}'
                ' · ${wallet.shortAddress}',
                style: text.bodySmall,
              ),
            ],
          ),
        ),
        IconButton(
          key: Key('remove-wallet-${wallet.id}'),
          tooltip: 'Remove $label',
          icon: const Icon(Icons.close),
          onPressed: onRemove,
        ),
      ],
    );
  }
}
