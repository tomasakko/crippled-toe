import 'package:material_ui/material_ui.dart';
import 'package:suite_ui/suite_ui.dart';

import '../../../../core/format/money.dart';

/// An exchange is connected but holds nothing yet, or only euros.
class EmptyWalletPanel extends StatelessWidget {
  const EmptyWalletPanel({super.key, this.cashEur = 0, this.onFindStart});

  final double cashEur;

  /// Opens Picks, where "Start with" suggests first coins within the budget;
  /// null hides the button (no picks in the information-only app).
  final VoidCallback? onFindStart;

  @override
  Widget build(BuildContext context) {
    final hasCash = cashEur > 0;
    return SuiteMessagePanel(
      key: const Key('empty-wallet'),
      icon: Icons.account_balance_wallet_outlined,
      title: hasCash ? '${formatEur(cashEur)} READY TO INVEST' : 'YOUR WALLET IS EMPTY',
      body: hasCash
          ? "Your euros are ready, but you haven't bought any coins yet. "
                'Once you do, they show up here with their value and how they move.'
          : "You're connected, but there's nothing in your account yet. "
                'Deposit euros or buy your first coin, then pull down to refresh.',
      primaryLabel: onFindStart == null ? null : 'See where to start',
      onPrimary: onFindStart,
    );
  }
}
