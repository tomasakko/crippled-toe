import 'package:flutter/services.dart';

/// Lets through what an amount can be typed with: `160`, `160.5`, `160,5`, `1,250`.
final euroInputFormatter = FilteringTextInputFormatter.allow(RegExp(r'[0-9.,]'));

final _commaGroups = RegExp(r'^[1-9]\d{0,2}(,\d{3})+(\.\d+)?$');
final _dotGroups = RegExp(r'^[1-9]\d{0,2}((\.\d{3})+,\d+|(\.\d{3}){2,})$');
final _trailingSeparator = RegExp(r'[.,]$');

/// The euros typed in [input], or null when it isn't an amount. Reads both
/// `83,250.50` (how the app writes it) and `83.250,50`; a lone comma or dot is
/// a decimal, except a comma before three digits: `1,250` is 1250.
double? parseEur(String input) {
  final typed = input.trim().replaceFirst(_trailingSeparator, '');
  final plain = _commaGroups.hasMatch(typed)
      ? typed.replaceAll(',', '')
      : _dotGroups.hasMatch(typed)
      ? typed.replaceAll('.', '').replaceAll(',', '.')
      : typed.replaceAll(',', '.');
  final amount = double.tryParse(plain);
  return amount != null && amount.isFinite ? amount : null;
}
