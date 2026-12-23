/// How to connect one exchange: what to do on its site and what it calls the two parts of a key.
class ExchangeSetup {
  const ExchangeSetup({
    required this.id,
    required this.name,
    required this.steps,
    required this.secretLabel,
    this.keyLabel = 'API key',
  });

  /// The id the backend uses, e.g. `kraken`.
  final String id;
  final String name;

  /// How to make a key that can only read.
  final List<String> steps;

  /// The exchange's name for the public part of the key.
  final String keyLabel;

  /// The exchange's name for the secret part of the key.
  final String secretLabel;

  static const bitvavo = ExchangeSetup(
    id: 'bitvavo',
    name: 'Bitvavo',
    secretLabel: 'API secret',
    steps: [
      "On bitvavo.com, turn on two-factor login if it isn't on, then open Settings › API › Add new API key.",
      'Name it "Crippled Toe" and tick View access only. Leave Trade and Withdraw off.',
      'Confirm with your 2FA code, then copy the key and the secret below. The secret is shown only once.',
    ],
  );

  static const kraken = ExchangeSetup(
    id: 'kraken',
    name: 'Kraken',
    secretLabel: 'Private key',
    steps: [
      'On pro.kraken.com, open the menu under the person icon, then Settings › API › Create API key.',
      'Name it "Crippled Toe" and tick only Query Funds and Query Ledger Entries. Leave everything else off.',
      'Choose Generate key, then copy the API key and the private key below. Keep the private key to yourself.',
    ],
  );

  static const coinbase = ExchangeSetup(
    id: 'coinbase',
    name: 'Coinbase',
    keyLabel: 'API key name',
    secretLabel: 'Private key',
    steps: [
      'On portal.cdp.coinbase.com, sign in with your Coinbase account, then open API Keys › Secret API keys › Create API key.',
      'Name it "Crippled Toe". Under API restrictions, tick only View. Leave Trade and Transfer off.',
      'Under Advanced settings, choose ECDSA as the signature algorithm. The other one does not work here.',
      'Create the key, then copy its name and the whole private key below, the BEGIN and END parts included.',
    ],
  );

  static const all = [bitvavo, kraken, coinbase];

  /// Null for a source without a key, like the demo wallet.
  static ExchangeSetup? find(String id) {
    for (final setup in all) {
      if (setup.id == id) return setup;
    }
    return null;
  }
}
