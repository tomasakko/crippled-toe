import 'dart:async';
import 'dart:convert';

import 'package:http/http.dart' as http;

/// The backend couldn't be used at all (not running, too slow, bad answer).
class BackendUnavailableException implements Exception {
  const BackendUnavailableException(this.message, {this.hint});

  /// What went wrong, for the user.
  final String message;

  /// What to try, e.g. how to start the backend.
  final String? hint;

  @override
  String toString() => hint == null ? message : '$message $hint';
}

/// Talks to the Crippled Toe backend, which holds every key; the app never sees one.
class BackendClient {
  BackendClient({required this.baseUrl, http.Client? client}) : _client = client ?? http.Client();

  final Uri baseUrl;
  final http.Client _client;

  static const defaultTimeout = Duration(seconds: 30);
  static const _json = {'Accept': 'application/json'};

  /// GETs [path] and decodes the JSON object, or throws [BackendUnavailableException].
  Future<Map<String, dynamic>> getJson(String path, {Duration timeout = defaultTimeout}) async {
    final response = await send(() => _client.get(baseUrl.resolve(path), headers: _json), timeout);
    if (response.statusCode != 200) {
      throw BackendUnavailableException(
        problemDetail(response) ??
            'The backend answered with an error (HTTP ${response.statusCode}).',
        hint: 'Check the backend console for details.',
      );
    }
    try {
      return jsonDecode(utf8.decode(response.bodyBytes)) as Map<String, dynamic>;
    } on Object {
      throw const BackendUnavailableException("The backend sent an answer the app can't read.");
    }
  }

  /// PUTs [body] as JSON to [path]; the caller judges the status.
  Future<http.Response> putJson(String path, Object body) => send(
    () => _client.put(
      baseUrl.resolve(path),
      headers: {..._json, 'Content-Type': 'application/json'},
      body: jsonEncode(body),
    ),
    defaultTimeout,
  );

  /// Runs a request, turning "backend not running" into [BackendUnavailableException].
  Future<http.Response> send(Future<http.Response> Function() request, Duration timeout) async {
    try {
      return await request().timeout(timeout);
    } on TimeoutException {
      throw BackendUnavailableException(
        'The backend at $baseUrl took too long to answer.',
        hint: 'Check that it is running, then try again.',
      );
    } on http.ClientException {
      throw BackendUnavailableException(
        "Can't reach the backend at $baseUrl.",
        hint:
            'Start it with `dotnet run --project backend/src/CrippledToe.Api`, '
            'then pull down to refresh.',
      );
    }
  }

  /// The `detail` of an RFC 7807 problem response, if there is one.
  static String? problemDetail(http.Response response) {
    try {
      final json = jsonDecode(utf8.decode(response.bodyBytes)) as Map<String, dynamic>;
      return json['detail'] as String?;
    } on Object {
      return null;
    }
  }

  void close() => _client.close();
}
