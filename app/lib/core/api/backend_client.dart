import 'dart:async';
import 'dart:convert';
import 'dart:typed_data';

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

/// The backend wants a login (no token, or it expired).
class BackendLoginRequiredException extends BackendUnavailableException {
  const BackendLoginRequiredException()
    : super('The backend needs you to sign in.', hint: 'Sign in under Settings › Backend.');
}

/// Talks to the Crippled Toe backend, which holds every key; the app never sees one.
class BackendClient {
  BackendClient({required this.baseUrl, this.token, http.Client? client})
    : _client = client ?? http.Client();

  final Uri baseUrl;

  /// Session token sent as `Authorization: Bearer`; null when signed out.
  final String? token;
  final http.Client _client;

  static const defaultTimeout = Duration(seconds: 30);
  static const _json = {'Accept': 'application/json'};

  Map<String, String> get _headers => {
    ..._json,
    if (token case final token?) 'Authorization': 'Bearer $token',
  };
  Map<String, String> get _jsonBody => {..._headers, 'Content-Type': 'application/json'};

  /// GETs [path] and decodes the JSON object, or throws [BackendUnavailableException].
  Future<Map<String, dynamic>> getJson(String path, {Duration timeout = defaultTimeout}) async =>
      _decoded<Map<String, dynamic>>(await _getOk(path, timeout));

  /// GETs [path] and decodes the JSON array, or throws [BackendUnavailableException].
  Future<List<dynamic>> getJsonList(String path, {Duration timeout = defaultTimeout}) async =>
      _decoded<List<dynamic>>(await _getOk(path, timeout));

  /// GETs [path] and returns the file as it is, or throws [BackendUnavailableException].
  Future<Uint8List> getBytes(String path, {Duration timeout = defaultTimeout}) async =>
      (await _getOk(path, timeout)).bodyBytes;

  Future<http.Response> _getOk(String path, Duration timeout) async {
    final response = await send(
      () => _client.get(baseUrl.resolve(path), headers: _headers),
      timeout,
    );
    if (response.statusCode != 200) {
      throw BackendUnavailableException(
        problemDetail(response) ??
            'The backend answered with an error (HTTP ${response.statusCode}).',
        hint: 'Check the backend console for details.',
      );
    }
    return response;
  }

  static T _decoded<T>(http.Response response) {
    try {
      return jsonDecode(utf8.decode(response.bodyBytes)) as T;
    } on Object {
      throw const BackendUnavailableException("The backend sent an answer the app can't read.");
    }
  }

  /// POSTs [body] as JSON to [path]; the caller judges the status.
  Future<http.Response> postJson(String path, Object body) => send(
    () => _client.post(baseUrl.resolve(path), headers: _jsonBody, body: jsonEncode(body)),
    defaultTimeout,
  );

  /// DELETEs [path], with an optional JSON [body]; the caller judges the status.
  Future<http.Response> delete(String path, {Object? body}) => send(
    () => _client.delete(
      baseUrl.resolve(path),
      headers: _jsonBody,
      body: body == null ? null : jsonEncode(body),
    ),
    defaultTimeout,
  );

  /// PUTs [body] as JSON to [path]; the caller judges the status.
  Future<http.Response> putJson(String path, Object body) => send(
    () => _client.put(baseUrl.resolve(path), headers: _jsonBody, body: jsonEncode(body)),
    defaultTimeout,
  );

  /// Runs a request, turning "backend not running" into [BackendUnavailableException]
  /// and "not signed in" into [BackendLoginRequiredException].
  Future<http.Response> send(Future<http.Response> Function() request, Duration timeout) async {
    final http.Response response;
    try {
      response = await request().timeout(timeout);
    } on TimeoutException {
      throw BackendUnavailableException(
        'The backend at $baseUrl took too long to answer.',
        hint: 'Check that it is running, then try again.',
      );
    } on Exception {
      // Not only http.ClientException: a refused certificate is a HandshakeException.
      throw BackendUnavailableException(
        "Can't reach the backend at $baseUrl.",
        hint:
            'Start it with `dotnet run --project backend/src/CrippledToe.Api`, '
            'then pull down to refresh.',
      );
    }
    if (response.statusCode == _unauthorized) throw const BackendLoginRequiredException();
    return response;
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

  static const _unauthorized = 401;
}
