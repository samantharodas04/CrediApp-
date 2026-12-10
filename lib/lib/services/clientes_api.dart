
import 'dart:convert';

import 'package:http/http.dart' as http;

import 'auth_api.dart';

class ClientesApi {
  static const String baseUrl =
      "http://10.0.2.2:5218/api/clientes";

  // ==========================================
  // ENCABEZADOS CON AUTENTICACIÓN JWT
  // ==========================================

  static Future<Map<String, String>> _headers({
    bool json = false,
  }) async {
    final token = await AuthApi.getToken();

    if (token == null || token.isEmpty) {
      throw Exception(
        "No hay una sesión activa. Inicia sesión nuevamente."
      );
    }

    return {
      "Accept": "application/json",
      if (json) "Content-Type": "application/json",
      "Authorization": "Bearer $token",
    };
  }

  // ==========================================
  // LISTAR CLIENTES
  // ==========================================

  static Future<List<Map<String, dynamic>>> listar(
    int usuarioId,
  ) async {
    final resp = await http
        .get(
          Uri.parse("$baseUrl/$usuarioId"),
          headers: await _headers(),
        )
        .timeout(const Duration(seconds: 12));

    if (resp.statusCode == 200) {
      if (resp.body.isEmpty) return [];

      final data = jsonDecode(resp.body) as List;

      return data
          .map((c) => Map<String, dynamic>.from(c))
          .toList();
    } else {
      throw Exception(
        "Error al listar clientes (${resp.statusCode}): ${resp.body}"
      );
    }
  }

  // ==========================================
  // CREAR CLIENTE
  // ==========================================

  static Future<String?> crear({
    required String dpi,
    required String nombre,
    String? email,
    String? telefono,
    required int usuarioId,
  }) async {
    final resp = await http.post(
      Uri.parse(baseUrl),
      headers: await _headers(json: true),
      body: jsonEncode({
        "dpi": dpi,
        "nombre": nombre,
        "email": email,
        "telefono": telefono,

        // Se conserva por compatibilidad con las pantallas.
        // El backend obtiene el propietario desde el JWT.
        "usuarioId": usuarioId,
      }),
    );

    if (resp.statusCode == 200) return null;

    return resp.body;
  }

  // ==========================================
  // ACTUALIZAR CLIENTE
  // ==========================================

  static Future<String?> actualizar({
    required int id,
    required String dpi,
    required String nombre,
    String? email,
    String? telefono,
    required int usuarioId,
  }) async {
    final resp = await http.put(
      Uri.parse("$baseUrl/$id"),
      headers: await _headers(json: true),
      body: jsonEncode({
        "id": id,
        "dpi": dpi,
        "nombre": nombre,
        "email": email,
        "telefono": telefono,

        // Se conserva por compatibilidad.
        // El backend no confía en este valor.
        "usuarioId": usuarioId,
      }),
    );

    if (resp.statusCode == 200) return null;

    return resp.body;
  }

  // ==========================================
  // ELIMINAR CLIENTE
  // ==========================================

  static Future<String?> eliminar(int id) async {
    final resp = await http
        .delete(
          Uri.parse("$baseUrl/$id"),
          headers: await _headers(),
        )
        .timeout(const Duration(seconds: 12));

    if (resp.statusCode == 200) return null;

    return resp.body;
  }

  // ==========================================
  // SCORE CREDITICIO
  // ==========================================

  static Future<Map<String, dynamic>> score({
    required int clienteId,
    required int usuarioId,
  }) async {
    final uri = Uri.parse("$baseUrl/$clienteId/score")
        .replace(
          queryParameters: {
            "usuarioId": usuarioId.toString(),
          },
        );

    final resp = await http
        .get(
          uri,
          headers: await _headers(),
        )
        .timeout(const Duration(seconds: 12));

    if (resp.statusCode != 200) {
      throw Exception(
        "Error al obtener score (${resp.statusCode}): ${resp.body}"
      );
    }

    final decoded = jsonDecode(resp.body);

    return decoded is Map<String, dynamic>
        ? decoded
        : Map<String, dynamic>.from(decoded as Map);
  }
}
