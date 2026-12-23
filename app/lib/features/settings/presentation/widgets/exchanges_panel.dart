import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:material_ui/material_ui.dart';
import 'package:suite_ui/suite_ui.dart';

import '../../../../core/widgets/section_heading.dart';
import '../../../portfolio/domain/exchange_setup.dart';
import '../../../portfolio/domain/holding.dart';
import '../../../portfolio/presentation/portfolio_providers.dart';
import '../../../portfolio/presentation/widgets/connect_exchange_panel.dart';
import '../../../portfolio/presentation/widgets/sync_status.dart';

/// Every exchange with its state, and a way to connect or disconnect it. Hidden while the
/// wallet can't be read; the backend panel below then says what's wrong.
class ExchangesPanel extends ConsumerStatefulWidget {
  const ExchangesPanel({super.key});

  @override
  ConsumerState<ExchangesPanel> createState() => _ExchangesPanelState();
}

enum _Step { connect, disconnect }

class _ExchangesPanelState extends ConsumerState<ExchangesPanel> {
  ({ExchangeSetup exchange, _Step step})? _open;
  String? _error;

  void _show(ExchangeSetup exchange, _Step step) => setState(() {
    _open = (exchange: exchange, step: step);
    _error = null;
  });

  void _close() {
    if (mounted) setState(() => _open = null);
  }

  Future<void> _connect(ExchangeSetup exchange, String apiKey, String apiSecret) async {
    await ref.read(exchangeKeysProvider).connectTo(exchange.id)(apiKey, apiSecret);
    _close();
  }

  Future<void> _disconnect(ExchangeSetup exchange) async {
    try {
      await ref.read(exchangeKeysProvider).disconnect(exchange.id);
      _close();
    } on Exception catch (e) {
      if (mounted) setState(() => _error = '$e');
    }
  }

  @override
  Widget build(BuildContext context) {
    final exchanges = ref.watch(portfolioProvider.select((p) => p.value?.exchanges));
    if (exchanges == null) return const SizedBox.shrink();
    final error = _error;

    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        SuitePanel(
          padding: const EdgeInsets.all(Tokens.space55),
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.stretch,
            children: [
              const SectionHeading('EXCHANGES'),
              for (final exchange in exchanges.where((e) => !e.isWallet)) ...[
                const SizedBox(height: Tokens.space4),
                _ExchangeRow(exchange: exchange, onAction: _show),
              ],
            ],
          ),
        ),
        const SizedBox(height: Tokens.space5),
        ...switch (_open) {
          (:final exchange, step: _Step.connect) => [
            ConnectExchangePanel(
              key: ValueKey(exchange.id),
              exchange: exchange,
              onConnect: (apiKey, apiSecret) => _connect(exchange, apiKey, apiSecret),
              onCancel: _close,
            ),
            const SizedBox(height: Tokens.space5),
          ],
          (:final exchange, step: _Step.disconnect) => [
            SuiteMessagePanel(
              icon: Icons.link_off,
              iconColor: SuiteColors.of(context).warning,
              title: 'DISCONNECT ${exchange.name.toUpperCase()}?',
              body:
                  'The backend forgets your key, and these coins leave your portfolio. '
                  'Your account at ${exchange.name} stays as it is. To connect again you need a key and its secret.',
              primaryLabel: 'Disconnect',
              onPrimary: () => _disconnect(exchange),
              secondaryLabel: 'Keep',
              onSecondary: _close,
              children: [
                if (error != null) ...[
                  const SizedBox(height: Tokens.space4),
                  SuiteNotice(text: error),
                ],
              ],
            ),
            const SizedBox(height: Tokens.space5),
          ],
          null => const [],
        },
      ],
    );
  }
}

class _ExchangeRow extends StatelessWidget {
  const _ExchangeRow({required this.exchange, required this.onAction});

  final ExchangeStatus exchange;
  final void Function(ExchangeSetup exchange, _Step step) onAction;

  @override
  Widget build(BuildContext context) {
    final setup = ExchangeSetup.find(exchange.id);
    final isOff = exchange.state == ExchangeState.notConfigured;
    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        SyncStatus(exchange: exchange),
        if (setup != null) ...[
          const SizedBox(height: Tokens.space3),
          Row(
            children: [
              Expanded(
                child: OutlinedButton(
                  key: Key('connect-button-${exchange.id}'),
                  onPressed: () => onAction(setup, _Step.connect),
                  child: Text(isOff ? 'Connect' : 'New key'),
                ),
              ),
              if (!isOff) ...[
                const SizedBox(width: Tokens.space3),
                Expanded(
                  child: OutlinedButton(
                    key: Key('disconnect-button-${exchange.id}'),
                    onPressed: () => onAction(setup, _Step.disconnect),
                    child: const Text('Disconnect'),
                  ),
                ),
              ],
            ],
          ),
        ],
      ],
    );
  }
}
