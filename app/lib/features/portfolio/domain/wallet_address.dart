/// A public address whose coins count towards the portfolio. It can only be looked at.
class WalletAddress {
  const WalletAddress({
    required this.id,
    required this.symbol,
    required this.address,
    this.name = '',
    this.amount,
  });

  final String id;

  /// The network's coin, e.g. `BTC`.
  final String symbol;
  final String address;

  /// The user's own name for it, e.g. "Ledger"; may be empty.
  final String name;

  /// Coins on the address, or null when it couldn't be read just now.
  final double? amount;

  /// Start and end of the address, enough to recognise it: `bc1qar…f5mdq`.
  String get shortAddress => address.length <= _shownEachSide * 2
      ? address
      : '${address.substring(0, _shownEachSide)}…${address.substring(address.length - _shownEachSide)}';

  static const _shownEachSide = 6;
}

final _hexPrivateKey = RegExp(r'^(0x)?[0-9a-fA-F]{64}$');
final _bitcoinPrivateKey = RegExp(
  r'^([5KL][1-9A-HJ-NP-Za-km-z]{50,51}|6P[1-9A-HJ-NP-Za-km-z]{56})$',
);
final _extendedKey = RegExp(r'^[a-zA-Z](pub|prv)[1-9A-HJ-NP-Za-km-z]{100,}$');
final _whitespace = RegExp(r'\s+');

/// Why [text] must not even be sent to the backend, or null when it may. Someone who
/// mixes up an address and a secret should hear it before the secret leaves the app.
String? walletAddressProblem(String text) {
  final typed = text.trim();
  final isExtended = _extendedKey.hasMatch(typed);
  if (typed.contains(_whitespace) ||
      _hexPrivateKey.hasMatch(typed) ||
      _bitcoinPrivateKey.hasMatch(typed) ||
      (isExtended && typed.substring(1).startsWith('prv'))) {
    return 'This looks like a recovery phrase or private key. Never give that to any app, '
        'this one included. Enter the public address: the one you share to receive coins.';
  }
  if (isExtended) {
    return 'This key covers a whole wallet, which is not supported yet. '
        'Add the addresses that hold coins one by one.';
  }
  return null;
}
