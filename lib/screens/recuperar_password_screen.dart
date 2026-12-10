import 'package:flutter/material.dart';

import '../services/auth_api.dart';
import '../services/cliente_auth_api.dart';

/// Pantalla compartida de recuperación de contraseña para tenderos y clientes.
/// esCliente=true utiliza /api/clientes-auth; false utiliza /api/auth.
class RecuperarPasswordScreen extends StatefulWidget {
  final bool esCliente;

  const RecuperarPasswordScreen({
    super.key,
    required this.esCliente,
  });

  @override
  State<RecuperarPasswordScreen> createState() =>
      _RecuperarPasswordScreenState();
}

class _RecuperarPasswordScreenState extends State<RecuperarPasswordScreen> {
  final _formKey = GlobalKey<FormState>();
  final _emailCtrl = TextEditingController();
  final _codigoCtrl = TextEditingController();
  final _passwordCtrl = TextEditingController();
  final _confirmarCtrl = TextEditingController();

  int _paso = 0;
  bool _loading = false;
  bool _mostrarPassword = false;
  bool _mostrarConfirmacion = false;
  String? _tokenRecuperacion;

  @override
  void dispose() {
    _emailCtrl.dispose();
    _codigoCtrl.dispose();
    _passwordCtrl.dispose();
    _confirmarCtrl.dispose();
    super.dispose();
  }

  Future<void> _solicitarCodigo() async {
    if (!_formKey.currentState!.validate()) return;
    setState(() => _loading = true);

    try {
      final email = _emailCtrl.text.trim();
      final respuesta = widget.esCliente
          ? await ClienteAuthApi.solicitarRecuperacion(email: email)
          : await AuthApi.solicitarRecuperacion(email: email);

      if (!mounted) return;
      setState(() => _paso = 1);
      _mostrarMensaje(
        respuesta['message']?.toString() ??
            'Si el correo corresponde a una cuenta activa, recibirás un código.',
        correcto: true,
      );
    } catch (e) {
      if (mounted) _mostrarMensaje(_limpiarError(e), correcto: false);
    } finally {
      if (mounted) setState(() => _loading = false);
    }
  }

  Future<void> _verificarCodigo() async {
    if (!_formKey.currentState!.validate()) return;
    setState(() => _loading = true);

    try {
      final respuesta = widget.esCliente
          ? await ClienteAuthApi.verificarRecuperacion(
              email: _emailCtrl.text.trim(),
              codigo: _codigoCtrl.text.trim(),
            )
          : await AuthApi.verificarRecuperacion(
              email: _emailCtrl.text.trim(),
              codigo: _codigoCtrl.text.trim(),
            );

      final token = respuesta['tokenRecuperacion']?.toString();
      if (token == null || token.isEmpty) {
        throw Exception('El servidor no devolvió el token de recuperación.');
      }

      if (!mounted) return;
      setState(() {
        _tokenRecuperacion = token;
        _paso = 2;
      });
      _mostrarMensaje(
        respuesta['message']?.toString() ??
            'Código verificado. Establece tu nueva contraseña.',
        correcto: true,
      );
    } catch (e) {
      if (mounted) _mostrarMensaje(_limpiarError(e), correcto: false);
    } finally {
      if (mounted) setState(() => _loading = false);
    }
  }

  Future<void> _restablecerPassword() async {
    if (!_formKey.currentState!.validate()) return;
    final token = _tokenRecuperacion;
    if (token == null || token.isEmpty) {
      _mostrarMensaje('La autorización ha caducado. Solicita otro código.',
          correcto: false);
      setState(() => _paso = 0);
      return;
    }

    setState(() => _loading = true);
    try {
      final email = _emailCtrl.text.trim();
      final respuesta = widget.esCliente
          ? await ClienteAuthApi.restablecerPassword(
              email: email,
              token: token,
              nuevaPassword: _passwordCtrl.text,
              confirmarPassword: _confirmarCtrl.text,
            )
          : await AuthApi.restablecerPassword(
              email: email,
              token: token,
              nuevaPassword: _passwordCtrl.text,
              confirmarPassword: _confirmarCtrl.text,
            );

      if (!mounted) return;
      _mostrarMensaje(
        respuesta['message']?.toString() ??
            'Contraseña actualizada correctamente.',
        correcto: true,
      );
      await Future<void>.delayed(const Duration(milliseconds: 700));
      if (!mounted) return;
      Navigator.pop(context);
    } catch (e) {
      if (mounted) _mostrarMensaje(_limpiarError(e), correcto: false);
    } finally {
      if (mounted) setState(() => _loading = false);
    }
  }

  String _limpiarError(Object error) {
    return error.toString().replaceFirst('Exception: ', '');
  }

  void _mostrarMensaje(String mensaje, {required bool correcto}) {
    ScaffoldMessenger.of(context)
      ..hideCurrentSnackBar()
      ..showSnackBar(
        SnackBar(
          content: Text(mensaje),
          backgroundColor: correcto ? Colors.green : Colors.red,
        ),
      );
  }

  String get _titulo => widget.esCliente
      ? 'Recuperar contraseña de cliente'
      : 'Recuperar contraseña de tendero';

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      appBar: AppBar(
        title: const Text('Recuperar contraseña'),
        backgroundColor: Colors.deepPurple,
        foregroundColor: Colors.white,
      ),
      body: GestureDetector(
        onTap: () => FocusScope.of(context).unfocus(),
        child: Center(
          child: SingleChildScrollView(
            padding: const EdgeInsets.all(24),
            child: ConstrainedBox(
              constraints: const BoxConstraints(maxWidth: 440),
              child: Card(
                elevation: 4,
                shape: RoundedRectangleBorder(
                  borderRadius: BorderRadius.circular(20),
                ),
                child: Padding(
                  padding: const EdgeInsets.all(22),
                  child: Form(
                    key: _formKey,
                    child: Column(
                      crossAxisAlignment: CrossAxisAlignment.stretch,
                      children: [
                        const Icon(
                          Icons.lock_reset,
                          size: 64,
                          color: Colors.deepPurple,
                        ),
                        const SizedBox(height: 12),
                        Text(
                          _titulo,
                          textAlign: TextAlign.center,
                          style: const TextStyle(
                            fontSize: 21,
                            fontWeight: FontWeight.bold,
                          ),
                        ),
                        const SizedBox(height: 8),
                        Text(
                          _paso == 0
                              ? 'Introduce el correo asociado a tu cuenta. Te enviaremos un código de seis dígitos.'
                              : _paso == 1
                                  ? 'Introduce el código de seis dígitos que recibiste por correo.'
                                  : 'Crea una contraseña nueva de al menos ocho caracteres.',
                          textAlign: TextAlign.center,
                          style: TextStyle(color: Colors.grey[700]),
                        ),
                        const SizedBox(height: 24),
                        if (_paso == 0) ...[
                          TextFormField(
                            controller: _emailCtrl,
                            keyboardType: TextInputType.emailAddress,
                            textInputAction: TextInputAction.done,
                            decoration: const InputDecoration(
                              labelText: 'Correo electrónico',
                              prefixIcon: Icon(Icons.email_outlined),
                              border: OutlineInputBorder(),
                            ),
                            validator: (value) {
                              final email = value?.trim() ?? '';
                              if (email.isEmpty || !email.contains('@') ||
                                  !email.contains('.')) {
                                return 'Introduce un correo válido.';
                              }
                              return null;
                            },
                          ),
                        ],
                        if (_paso == 1) ...[
                          TextFormField(
                            controller: _emailCtrl,
                            readOnly: true,
                            decoration: const InputDecoration(
                              labelText: 'Correo electrónico',
                              prefixIcon: Icon(Icons.email_outlined),
                              border: OutlineInputBorder(),
                            ),
                          ),
                          const SizedBox(height: 16),
                          TextFormField(
                            controller: _codigoCtrl,
                            keyboardType: TextInputType.number,
                            maxLength: 6,
                            textInputAction: TextInputAction.done,
                            decoration: const InputDecoration(
                              labelText: 'Código de seis dígitos',
                              prefixIcon: Icon(Icons.password),
                              border: OutlineInputBorder(),
                              counterText: '',
                            ),
                            validator: (value) {
                              final codigo = value?.trim() ?? '';
                              if (codigo.length != 6 ||
                                  !RegExp(r'^\d{6}$').hasMatch(codigo)) {
                                return 'El código debe tener seis dígitos.';
                              }
                              return null;
                            },
                          ),
                          Align(
                            alignment: Alignment.centerRight,
                            child: TextButton(
                              onPressed: _loading
                                  ? null
                                  : () {
                                      setState(() {
                                        _paso = 0;
                                        _codigoCtrl.clear();
                                      });
                                    },
                              child: const Text('Cambiar correo'),
                            ),
                          ),
                        ],
                        if (_paso == 2) ...[
                          TextFormField(
                            controller: _passwordCtrl,
                            obscureText: !_mostrarPassword,
                            decoration: InputDecoration(
                              labelText: 'Nueva contraseña',
                              prefixIcon: const Icon(Icons.lock_outline),
                              border: const OutlineInputBorder(),
                              suffixIcon: IconButton(
                                onPressed: () => setState(
                                  () => _mostrarPassword = !_mostrarPassword,
                                ),
                                icon: Icon(_mostrarPassword
                                    ? Icons.visibility_off
                                    : Icons.visibility),
                              ),
                            ),
                            validator: (value) {
                              if (value == null || value.length < 8) {
                                return 'Debe tener al menos 8 caracteres.';
                              }
                              return null;
                            },
                          ),
                          const SizedBox(height: 16),
                          TextFormField(
                            controller: _confirmarCtrl,
                            obscureText: !_mostrarConfirmacion,
                            decoration: InputDecoration(
                              labelText: 'Confirmar contraseña',
                              prefixIcon:
                                  const Icon(Icons.lock_person_outlined),
                              border: const OutlineInputBorder(),
                              suffixIcon: IconButton(
                                onPressed: () => setState(
                                  () => _mostrarConfirmacion =
                                      !_mostrarConfirmacion,
                                ),
                                icon: Icon(_mostrarConfirmacion
                                    ? Icons.visibility_off
                                    : Icons.visibility),
                              ),
                            ),
                            validator: (value) {
                              if (value != _passwordCtrl.text) {
                                return 'Las contraseñas no coinciden.';
                              }
                              return null;
                            },
                          ),
                        ],
                        const SizedBox(height: 22),
                        SizedBox(
                          height: 48,
                          child: ElevatedButton(
                            onPressed: _loading
                                ? null
                                : _paso == 0
                                    ? _solicitarCodigo
                                    : _paso == 1
                                        ? _verificarCodigo
                                        : _restablecerPassword,
                            style: ElevatedButton.styleFrom(
                              backgroundColor: Colors.deepPurple,
                              foregroundColor: Colors.white,
                              shape: RoundedRectangleBorder(
                                borderRadius: BorderRadius.circular(10),
                              ),
                            ),
                            child: _loading
                                ? const SizedBox(
                                    width: 22,
                                    height: 22,
                                    child: CircularProgressIndicator(
                                      strokeWidth: 2,
                                      color: Colors.white,
                                    ),
                                  )
                                : Text(
                                    _paso == 0
                                        ? 'Enviar código'
                                        : _paso == 1
                                            ? 'Verificar código'
                                            : 'Guardar nueva contraseña',
                                  ),
                          ),
                        ),
                        const SizedBox(height: 8),
                        TextButton(
                          onPressed: _loading ? null : () => Navigator.pop(context),
                          child: const Text('Volver al inicio de sesión'),
                        ),
                      ],
                    ),
                  ),
                ),
              ),
            ),
          ),
        ),
      ),
    );
  }
}
