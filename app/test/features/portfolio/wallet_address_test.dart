import 'dart:convert';

import 'package:crippled_toe/core/api/backend_client.dart';
import 'package:crippled_toe/features/portfolio/data/api_portfolio_repository.dart';
import 'package:crippled_toe/features/portfolio/domain/portfolio_repository.dart';
import 'package:crippled_toe/features/portfolio/domain/wallet_address.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';

void main() {
  test('secrets are stopped before they leave the app', () {
    for (final secret in [
      'abandon ability able about above absent absorb abstract absurd abuse access accident',
      '0x${'ab' * 32}',
      'ab' * 32,
      'L${'a' * 51}',
      '6P${'a' * 56}',
      'xprv${'a' * 107}',
    ]) {
      expect(walletAddressProblem(secret), contains('private key'), reason: secret);
    }
    expect(walletAddressProblem('zpub${'a' * 107}'), contains('one by one'));
  });

  test('public addresses may go to the backend', () {
    for (final address in [
      ' 1A1zP1eP5QGefi2DMPTfTL5SLmv7DivfNa ',
      'bc1qar0srrr7xfkvy5l643lydnw9re59gtzzwf5mdq',
      '0x00000000219ab540356cBB839Cbe05303d7705Fa',
      'kaspa:qr760ctc2ygmpart0lae90v9hwhzu0klf7dp9x4tgp78mvd89k4c2gsxlf5fj',
    ]) {
      expect(walletAddressProblem(address), isNull, reason: address);
    }
  });

  test('the repository reads, adds and removes addresses', () async {
    final asked = <String>[];
    final repository = ApiPortfolioRepository(
      BackendClient(
        baseUrl: Uri.parse('http://localhost:5080'),
        client: MockClient((request) async {
          asked.add('${request.method} ${request.url.path} ${request.body}');
          return switch (request.method) {
            'GET' => http.Response(
              '[{"id":"1","symbol":"BTC","address":"bc1qar0srrr7xfkvy5l643","name":"Ledger","amount":0.5},'
              '{"id":"2","symbol":"KAS","address":"kaspa:q","name":"","amount":null}]',
              200,
            ),
            'POST' when request.body.contains('bad') => http.Response(
              jsonEncode({'detail': 'Not an address.'}),
              422,
            ),
            'POST' => http.Response('{}', 201),
            _ => http.Response('', 204),
          };
        }),
      ),
    );

    final [ledger, kaspa] = await repository.fetchWalletAddresses();
    expect((ledger.name, ledger.amount, ledger.shortAddress), ('Ledger', 0.5, 'bc1qar…y5l643'));
    expect((kaspa.amount, kaspa.shortAddress), (null, 'kaspa:q'));
    await repository.addWalletAddress('good', name: 'Ledger');
    await repository.removeWalletAddress('1');
    await expectLater(
      repository.addWalletAddress('bad'),
      throwsA(
        isA<ExchangeConnectException>().having((e) => e.message, 'message', 'Not an address.'),
      ),
    );
    expect(asked[1], 'POST /api/wallets {"address":"good","name":"Ledger"}');
    expect(asked[2], startsWith('DELETE /api/wallets/1'));
  });
}
