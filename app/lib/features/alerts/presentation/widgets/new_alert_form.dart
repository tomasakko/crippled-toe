import 'package:flutter/services.dart';
import 'package:material_ui/material_ui.dart';
import 'package:suite_ui/suite_ui.dart';

import '../../../../core/format/money.dart';
import '../../../../core/theme/coin_colors.dart';
import '../../domain/price_alert.dart';

/// Saves an alert; throws [AlertRequestException] with a reason when refused.
typedef SaveAlert = Future<void> Function(
  String symbol,
  AlertDirection direction,
  double targetEur,
);

/// Pick a coin, above/below and a price, then save.
class NewAlertForm extends StatefulWidget {
  const NewAlertForm({super.key, required this.coins, required this.prices, required this.onSave});

  final List<String> coins;

  /// Current price per coin, for "Now SOL €147.06".
  final Map<String, double> prices;
  final SaveAlert onSave;

  @override
  State<NewAlertForm> createState() => _NewAlertFormState();
}

class _NewAlertFormState extends State<NewAlertForm> {
  final _price = TextEditingController();
  late String _coin = widget.coins.first;
  var _direction = AlertDirection.above;
  var _isSaving = false;
  String? _error;

  /// Accepts "160", "160.5" and "160,5".
  static final _priceInput = FilteringTextInputFormatter.allow(RegExp(r'[0-9.,]'));

  @override
  void dispose() {
    _price.dispose();
    super.dispose();
  }

  double? get _target => double.tryParse(_price.text.replaceAll(',', '.'));

  Future<void> _save() async {
    final target = _target;
    if (target == null || target <= 0) {
      setState(() => _error = 'Enter a price in euros, e.g. 160 or 0.42.');
      return;
    }
    setState(() {
      _isSaving = true;
      _error = null;
    });
    try {
      await widget.onSave(_coin, _direction, target);
      _price.clear();
    } on AlertRequestException catch (e) {
      _error = e.message;
    } on Object catch (e) {
      _error = 'Could not save the alert: $e';
    } finally {
      if (mounted) setState(() => _isSaving = false);
    }
  }

  @override
  Widget build(BuildContext context) {
    final colors = SuiteColors.of(context);
    final text = Theme.of(context).textTheme;
    final now = widget.prices[_coin];
    final error = _error;
    return SuitePanel(
      padding: const EdgeInsets.all(Tokens.space55),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          Text(
            'NEW ALERT',
            style: text.headlineSmall?.copyWith(fontSize: Tokens.fontSizeLg, color: colors.accent),
          ),
          const SizedBox(height: Tokens.space5),
          Text('COIN', style: text.labelSmall),
          const SizedBox(height: Tokens.space3),
          SuiteChoiceChips<String>(
            semanticLabel: 'Coin',
            choices: [
              for (final coin in widget.coins)
                SuiteChoice(
                  value: coin,
                  label: coin,
                  tone: coinColor(coin),
                  key: Key('coin-$coin'),
                ),
            ],
            selected: _coin,
            onChanged: (coin) => setState(() => _coin = coin),
          ),
          const SizedBox(height: Tokens.space5),
          Text('WHEN PRICE GOES', style: text.labelSmall),
          const SizedBox(height: Tokens.space3),
          SuiteSegmentedControl<AlertDirection>(
            semanticLabel: 'When price goes',
            segments: const [
              SuiteSegment(
                value: AlertDirection.above,
                label: '▲ ABOVE',
                key: Key('direction-above'),
              ),
              SuiteSegment(
                value: AlertDirection.below,
                label: '▼ BELOW',
                key: Key('direction-below'),
              ),
            ],
            selected: _direction,
            onChanged: (direction) => setState(() => _direction = direction),
          ),
          const SizedBox(height: Tokens.space5),
          TextField(
            key: const Key('alert-price'),
            controller: _price,
            keyboardType: const TextInputType.numberWithOptions(decimal: true),
            inputFormatters: [_priceInput],
            decoration: const InputDecoration(labelText: 'Price (€)'),
            onSubmitted: (_) => _save(),
          ),
          const SizedBox(height: Tokens.space3),
          Text(
            now == null ? 'Now: no live price yet' : 'Now $_coin ${formatPriceEur(now)}',
            style: text.bodySmall,
          ),
          if (error != null) ...[
            const SizedBox(height: Tokens.space4),
            SuiteNotice(key: const Key('alert-error'), text: error),
          ],
          const SizedBox(height: Tokens.space5),
          FilledButton(
            key: const Key('save-alert'),
            onPressed: _isSaving ? null : _save,
            child: Text(_isSaving ? 'Saving…' : 'Save alert'),
          ),
        ],
      ),
    );
  }
}
