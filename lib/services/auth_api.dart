
import 'dart:convert';

import 'package:http/http.dart' as http;
import 'package:flutter_secure_storage/flutter_secure_storage.dart';

class AuthApi {
  static const String baseUrl = "http://10.0.2.2:5218/api/auth";

  static const FlutterSecureStorage _storage =
      FlutterSecureStorage();

  static const String _tokenKey = "access_token";

  // ====================
  // OBTENER TOKEN
  // ====================

  static Future<String?> getToken() async {
    return await _storage.read(key: _tokenKey);
  }

  // ====================
  // ELIMINAR TOKEN
  // ====================

  static Future<void> clearToken() async {
    await _storage.delete(key: _tokenKey);
  }

  // ====================
  // REGISTRO
  // ====================

  static Future<String?> register({
    required String nombre,
    required String apellido,
    required String nombreTienda,
    required String email,
    required String dpi,
    required String password,
  }) async {
    try {
      final response = await http.post(
        Uri.parse("$baseUrl/register"),
        headers: {
          "Content-Type": "application/json",
        },
        body: jsonEncode({
          "nombre": nombre,
          "apellido": apellido,
          "nombreTienda": nombreTienda,
          "email": email,
          "dpi": dpi,
          "password": password,
        }),
      );

      if (response.statusCode == 200) {
        return null;
      }

      try {
        final error = jsonDecode(response.body);

        if (error is Map && error.containsKey("message")) {
          return error["message"].toString();
        }

        return error.toString();
      } catch (_) {
        return response.body;
      }
    } catch (e) {
      return "Error de conexión con el servidor: $e";
    }
  }

  // ====================
  // LOGIN
  // ====================

  static Future<Map<String, dynamic>> login({
    required String email,
    required String password,
  }) async {
    try {
      final response = await http.post(
        Uri.parse("$baseUrl/login"),
        headers: {
          "Content-Type": "application/json",
        },
        body: jsonEncode({
          "email": email,
          "password": password,
        }),
      );

      if (response.statusCode == 200) {
        final data = jsonDecode(response.body);

        final token = data["token"]?.toString();

        if (token == null || token.isEmpty) {
          return {
            "success": false,
            "message": "El servidor no devolvió un token JWT."
          };
        }

        // Guardar JWT de forma segura
        await _storage.write(
          key: _tokenKey,
          value: token,
        );

        // Verificar que el backend acepte el JWT
        final verification = await verifySession();

        if (verification["success"] != true) {
          // Si el token no es válido, eliminarlo
          await clearToken();

          return {
            "success": false,
            "message":
                "El login fue correcto, pero falló la validación JWT: "
                "${verification["message"]}"
          };
        }

        print("JWT validado correctamente desde Flutter.");
        print("Datos recibidos: ${verification["data"]}");

        return {
          "success": true,
          "usuario": data["usuario"],
          "token": token,
        };
      }

      return {
        "success": false,
        "message": response.body,
      };
    } catch (e) {
      return {
        "success": false,
        "message": "Error de conexión: $e",
      };
    }
  }

  // ====================
  // RECUPERACIÓN DE CONTRASEÑA
  // ====================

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
    final response = await http
        .post(
          Uri.parse('$baseUrl/$endpoint'),
          headers: {'Content-Type': 'application/json'},
          body: jsonEncode(body),
        )
        .timeout(const Duration(seconds: 15));

    Map<String, dynamic> data;
    try {
      final decoded = jsonDecode(response.body);
      data = decoded is Map<String, dynamic>
          ? decoded
          : <String, dynamic>{'message': 'Respuesta inesperada del servidor.'};
    } catch (_) {
      data = <String, dynamic>{
        'message': 'Error ${response.statusCode}: ${response.body}',
      };
    }

    if (response.statusCode < 200 || response.statusCode >= 300) {
      throw Exception(
        data['message']?.toString() ??
            'No se pudo completar la recuperación de contraseña.',
      );
    }

    return data;
  }

  // ====================
  // VERIFICAR SESIÓN JWT
  // ====================

  static Future<Map<String, dynamic>> verifySession() async {
    try {
      // Recuperar el token guardado
      final token = await getToken();

      if (token == null || token.isEmpty) {
        return {
          "success": false,
          "message": "No hay un token guardado."
        };
      }

      // Consultar endpoint protegido
      final response = await http.get(
        Uri.parse("$baseUrl/me"),
        headers: {
          "Accept": "application/json",
          "Authorization": "Bearer $token",
        },
      );

      if (response.statusCode == 200) {
        return {
          "success": true,
          "data": jsonDecode(response.body),
        };
      }

      return {
        "success": false,
        "statusCode": response.statusCode,
        "message": response.statusCode == 401
            ? "El servidor rechazó el token. La sesión no es válida."
            : "Error al verificar la sesión: ${response.statusCode}",
      };
    } catch (e) {
      return {
        "success": false,
        "message": "Error al verificar la sesión: $e",
      };
    }
  }
}
