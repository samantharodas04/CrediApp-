
import 'dart:convert';
import 'package:http/http.dart' as http;

class ClienteAuthApi {
  static const String baseUrl = 'http://10.0.2.2:5218';

  // --------------------------------------------------
  // PASO 1: SOLICITAR CÓDIGO OTP
  // --------------------------------------------------

  static Future<Map<String, dynamic>> solicitarCodigo({
    required String dpi,
    required String email,
  }) async {
    final uri = Uri.parse(
      '$baseUrl/api/clientes-auth/solicitar-codigo',
    );

    final resp = await http.post(
      uri,
      headers: {'Content-Type': 'application/json'},
      body: jsonEncode({
        'dpi': dpi,
        'email': email,
      }),
    );

    final data = _decodeResponse(resp);

    if (resp.statusCode != 200) {
      throw Exception(
        data['message'] ?? 'No se pudo solicitar el código.',
      );
    }

    return data;
  }

  // --------------------------------------------------
  // PASO 2: VERIFICAR CÓDIGO OTP
  // --------------------------------------------------

  static Future<Map<String, dynamic>> verificarCodigo({
    required String dpi,
    required String email,
    required String codigo,
  }) async {
    final uri = Uri.parse(
      '$baseUrl/api/clientes-auth/verificar-codigo',
    );

    final resp = await http.post(
      uri,
      headers: {'Content-Type': 'application/json'},
      body: jsonEncode({
        'dpi': dpi,
        'email': email,
        'codigo': codigo,
      }),
    );

    final data = _decodeResponse(resp);

    if (resp.statusCode != 200) {
      throw Exception(
        data['message'] ?? 'No se pudo verificar el código.',
      );
    }

    return data;
  }

  // --------------------------------------------------
  // PASO 3: ACTIVAR CUENTA
  // --------------------------------------------------

  static Future<Map<String, dynamic>> activarCuentaCliente({
    required String dpi,
    required String email,
    required String tokenActivacion,
    required String password,
  }) async {
    final uri = Uri.parse(
      '$baseUrl/api/clientes-auth/activar-cuenta',
    );

    final resp = await http.post(
      uri,
      headers: {'Content-Type': 'application/json'},
      body: jsonEncode({
        'dpi': dpi,
        'email': email,
        'tokenActivacion': tokenActivacion,
        'password': password,
      }),
    );

    final data = _decodeResponse(resp);

    if (resp.statusCode != 200) {
      throw Exception(
        data['message'] ?? 'No se pudo activar la cuenta.',
      );
    }

    return data;
  }

  // --------------------------------------------------
  // LOGIN DE CLIENTE
  // --------------------------------------------------

  static Future<Map<String, dynamic>> loginCliente({
    required String email,
    required String password,
  }) async {
    final uri = Uri.parse(
      '$baseUrl/api/clientes-auth/login-cliente',
    );

    final resp = await http.post(
      uri,
      headers: {'Content-Type': 'application/json'},
      body: jsonEncode({
        'email': email,
        'password': password,
      }),
    );

    final data = _decodeResponse(resp);

    if (resp.statusCode != 200) {
      throw Exception(
        data['message'] ?? 'Error al iniciar sesión.',
      );
    }

    return data;
  }

  // --------------------------------------------------
  // RECUPERACIÓN DE CONTRASEÑA
  // --------------------------------------------------

  static Future<Map<String, dynamic>> solicitarRecuperacion({
    required String email,
  }) async {
    return _postRecuperacion('recuperar-password', {
      'email': email,
    });
  }

  static Future<Map<String, dynamic>> verificarRecuperacion({
    required String email,
    required String codigo,
  }) async {
    return _postRecuperacion('verificar-recuperacion', {
      'email': email,
      'codigo': codigo,
    });
  }

  static Future<Map<String, dynamic>> restablecerPassword({
    required String email,
    required String token,
    required String nuevaPassword,
    required String confirmarPassword,
  }) async {
    return _postRecuperacion('restablecer-password', {
      'email': email,
      'token': token,
      'nuevaPassword': nuevaPassword,
      'confirmarPassword': confirmarPassword,
    });
  }

  static Future<Map<String, dynamic>> _postRecuperacion(
    String endpoint,
    Map<String, dynamic> body,
  ) async {
    final uri = Uri.parse('$baseUrl/api/clientes-auth/$endpoint');
    final resp = await http
        .post(
          uri,
          headers: {'Content-Type': 'application/json'},
          body: jsonEncode(body),
        )
        .timeout(const Duration(seconds: 15));

    final data = _decodeResponse(resp);
    if (resp.statusCode < 200 || resp.statusCode >= 300) {
      throw Exception(
        data['message'] ??
            'No se pudo completar la recuperación de contraseña.',
      );
    }
    return data;
  }

  // --------------------------------------------------
  // PROCESAR RESPUESTAS
  // --------------------------------------------------

  static Map<String, dynamic> _decodeResponse(
    http.Response resp,
  ) {
    try {
      final decoded = jsonDecode(resp.body);

      if (decoded is Map<String, dynamic>) {
        return decoded;
      }

      return {
        'message': 'Respuesta inesperada del servidor.',
      };
    } catch (_) {
      return {
        'message': 'Error ${resp.statusCode}: ${resp.body}',
      };
    }
  }
}
