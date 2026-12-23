import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:material_ui/material_ui.dart';
import 'package:suite_ui/suite_ui.dart';

import '../../../core/api/backend_client.dart';
import '../../../core/config/app_config.dart';
import '../../../core/layout/page_list_view.dart';
import '../../../core/widgets/load_error_panel.dart';
import '../domain/price_alert.dart';
import 'alerts_providers.dart';
import 'widgets/alert_tile.dart';
import 'widgets/new_alert_form.dart';

enum _AlertsTab { active, triggered }

/// Price alerts: armed and triggered ones with on/off switches, plus the
/// new-alert form (below the list on phones, beside it on desktop).
class AlertsScreen extends ConsumerStatefulWidget {
  const AlertsScreen({super.key});

  @override
  ConsumerState<AlertsScreen> createState() => _AlertsScreenState();
}

class _AlertsScreenState extends ConsumerState<AlertsScreen> {
  final _formKey = GlobalKey();
  var _tab = _AlertsTab.active;
  String? _actionError;

  Future<void> _run(Future<void> Function() action) async {
    setState(() => _actionError = null);
    try {
      await action();
    } on Object catch (e) {
      if (!mounted) return;
      setState(() => _actionError = e is BackendUnavailableException ? e.message : '$e');
    }
  }

  @override
  Widget build(BuildContext context) {
    final alerts = ref.watch(alertsProvider);
    final isDesktop = MediaQuery.sizeOf(context).width >= Tokens.breakpointDesktop;
    final form = KeyedSubtree(
      key: _formKey,
      child: NewAlertForm(
        coins: ref.watch(alertCoinChoicesProvider),
        prices: {
          for (final tick in (ref.watch(alertPricesProvider).value ?? const {}).values)
            tick.symbol: tick.priceEur,
        },
        onSave: (symbol, direction, target) => ref
            .read(alertsProvider.notifier)
            .create(symbol: symbol, direction: direction, targetEur: target)
            .then((_) {
              if (mounted) setState(() => _tab = _AlertsTab.active);
            }),
      ),
    );

    return Scaffold(
      appBar: AppBar(
        title: const Text('ALERTS'),
        actions: [
          if (!isDesktop)
            SuiteIconButton(
              icon: Icons.add,
              label: 'New price alert',
              onPressed: () => Scrollable.ensureVisible(
                _formKey.currentContext!,
                duration: Tokens.motionDurationStandard,
              ),
            ),
          const SizedBox(width: Tokens.space4),
        ],
      ),
      body: switch (alerts) {
        AsyncValue(:final value?) => _AlertsBody(
          alerts: value,
          tab: _tab,
          onTab: (tab) => setState(() => _tab = tab),
          form: form,
          isDesktop: isDesktop,
          error: _actionError,
          onSwitch: (alert, on) =>
              _run(() => ref.read(alertsProvider.notifier).setEnabled(alert.id, isEnabled: on)),
          onDelete: (alert) => _run(() => ref.read(alertsProvider.notifier).delete(alert.id)),
        ),
        AsyncValue(:final error?) => ListView(
          padding: const EdgeInsets.all(Tokens.space55),
          children: [
            LoadErrorPanel(
              key: const Key('alerts-unreachable'),
              title: "CAN'T LOAD YOUR ALERTS",
              error: error,
              onRetry: () => ref.invalidate(alertsProvider),
            ),
          ],
        ),
        _ => const Center(child: CircularProgressIndicator()),
      },
    );
  }
}

class _AlertsBody extends ConsumerWidget {
  const _AlertsBody({
    required this.alerts,
    required this.tab,
    required this.onTab,
    required this.form,
    required this.isDesktop,
    required this.error,
    required this.onSwitch,
    required this.onDelete,
  });

  final List<PriceAlert> alerts;
  final _AlertsTab tab;
  final ValueChanged<_AlertsTab> onTab;
  final Widget form;
  final bool isDesktop;
  final String? error;
  final void Function(PriceAlert alert, bool isEnabled) onSwitch;
  final Future<void> Function(PriceAlert alert) onDelete;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final text = Theme.of(context).textTheme;
    final prices = ref.watch(alertPricesProvider).value ?? const {};
    final triggered = alerts.where((a) => a.hasTriggered).toList();
    final active = alerts.where((a) => !a.hasTriggered).toList();
    final shown = tab == _AlertsTab.active ? active : triggered;
    final isPushOn = ref.watch(pushRegistrationProvider).value ?? false;
    final error = this.error;

    final list = Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        SuiteSegmentedControl<_AlertsTab>(
          semanticLabel: 'Show alerts',
          segments: [
            SuiteSegment(
              value: _AlertsTab.active,
              label: 'ACTIVE (${active.length})',
              key: const Key('tab-active'),
            ),
            SuiteSegment(
              value: _AlertsTab.triggered,
              label: 'TRIGGERED (${triggered.length})',
              key: const Key('tab-triggered'),
            ),
          ],
          selected: tab,
          onChanged: onTab,
        ),
        const SizedBox(height: Tokens.space5),
        if (error != null) ...[SuiteNotice(text: error), const SizedBox(height: Tokens.space4)],
        if (shown.isEmpty)
          Padding(
            padding: const EdgeInsets.symmetric(vertical: Tokens.space6),
            child: Text(
              tab == _AlertsTab.active
                  ? 'No alerts yet. Pick a coin and a price, and the app tells you when it gets there.'
                  : 'No alert has fired yet.',
              key: const Key('alerts-empty'),
              style: text.bodyMedium,
            ),
          ),
        for (final alert in shown) ...[
          AlertTile(
            key: Key('alert-${alert.id}'),
            alert: alert,
            nowEur: prices[alert.symbol]?.priceEur,
            onSwitch: (on) => onSwitch(alert, on),
            onDelete: () => onDelete(alert),
          ),
          const SizedBox(height: Tokens.space3),
        ],
        if (!isPushOn && !AppConfig.demoData) ...[
          const SizedBox(height: Tokens.space4),
          const SuiteNotice(
            icon: Icons.notifications_off_outlined,
            text:
                'Alerts show here and in the open app. Push to your phone comes once Firebase is set up '
                '(see backend/README.md, "Push notifications").',
          ),
        ],
      ],
    );

    return PageListView(
      children: [
        if (isDesktop)
          Row(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Expanded(child: list),
              const SizedBox(width: Tokens.space7),
              SizedBox(width: Tokens.sizeSidePanel, child: form),
            ],
          )
        else ...[
          list,
          const SizedBox(height: Tokens.space6),
          form,
        ],
        const SizedBox(height: Tokens.space7),
      ],
    );
  }
}
