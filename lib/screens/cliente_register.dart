
import 'package:flutter/material.dart';
import '../services/cliente_auth_api.dart';

class ClienteRegisterScreen extends StatefulWidget {
  const ClienteRegisterScreen({super.key});

  @override
  State<ClienteRegisterScreen> createState() =>
      _ClienteRegisterScreenState();
}

class _ClienteRegisterScreenState
    extends State<ClienteRegisterScreen> {
  int _currentStep = 0;
  bool _loading = false;

  // PASO 1: DATOS DEL CLIENTE
  final _formPaso1Key = GlobalKey<FormState>();
  final _dpiCtrl = TextEditingController();
  final _emailCtrl = TextEditingController();

  // PASO 2: VERIFICACIÓN OTP
  final _formPaso2Key = GlobalKey<FormState>();
  final _codigoCtrl = TextEditingController();

  // PASO 3: CREAR CONTRASEÑA
  final _formPaso3Key = GlobalKey<FormState>();
  final _passCtrl = TextEditingController();
  final _pass2Ctrl = TextEditingController();

  // TOKEN TEMPORAL DE ACTIVACIÓN
  String? _tokenActivacion;

  @override
  void dispose() {
    _dpiCtrl.dispose();
    _emailCtrl.dispose();
    _codigoCtrl.dispose();
    _passCtrl.dispose();
    _pass2Ctrl.dispose();
    super.dispose();
  }

  // ==================================================
  // MENSAJES
  // ==================================================

  void _mostrarMensaje(
    String mensaje, {
    bool error = false,
  }) {
    if (!mounted) return;

    ScaffoldMessenger.of(context).showSnackBar(
      SnackBar(
        content: Text(mensaje),
        backgroundColor: error ? Colors.red : Colors.green,
      ),
    );
  }

  // ==================================================
  // PASO 1: SOLICITAR CÓDIGO OTP
  // ==================================================

  Future<void> _solicitarCodigo() async {
    if (!_formPaso1Key.currentState!.validate()) return;

    setState(() => _loading = true);

    try {
      final respuesta = await ClienteAuthApi.solicitarCodigo(
        dpi: _dpiCtrl.text.trim(),
        email: _emailCtrl.text.trim(),
      );

      if (!mounted) return;

      _mostrarMensaje(
        respuesta['message'] ??
            'Si los datos corresponden a una cuenta elegible, recibirás un código.',
      );

      setState(() {
        _currentStep = 1;
        _codigoCtrl.clear();
      });
    } catch (e) {
      _mostrarMensaje(
        'Error al solicitar el código: $e',
        error: true,
      );
    } finally {
      if (mounted) {
        setState(() => _loading = false);
      }
    }
  }

  // ==================================================
  // PASO 2: VERIFICAR CÓDIGO OTP
  // ==================================================

  Future<void> _verificarCodigo() async {
    if (!_formPaso2Key.currentState!.validate()) return;

    setState(() => _loading = true);

    try {
      final respuesta = await ClienteAuthApi.verificarCodigo(
        dpi: _dpiCtrl.text.trim(),
        email: _emailCtrl.text.trim(),
        codigo: _codigoCtrl.text.trim(),
      );

      final token = respuesta['tokenActivacion'];

      if (token == null || token.toString().isEmpty) {
        throw Exception(
          'El servidor no devolvió el token de activación.',
        );
      }

      if (!mounted) return;

      setState(() {
        _tokenActivacion = token.toString();
        _currentStep = 2;
      });

      _mostrarMensaje(
        'Correo verificado correctamente. Ya puedes crear tu contraseña.',
      );
    } catch (e) {
      _mostrarMensaje(
        'Error al verificar el código: $e',
        error: true,
      );
    } finally {
      if (mounted) {
        setState(() => _loading = false);
      }
    }
  }

  // ==================================================
  // PASO 3: ACTIVAR CUENTA
  // ==================================================

  Future<void> _activarCuenta() async {
    if (!_formPaso3Key.currentState!.validate()) return;

    if (_tokenActivacion == null) {
      _mostrarMensaje(
        'No existe una autorización válida. Verifica nuevamente tu correo.',
        error: true,
      );
      return;
    }

    setState(() => _loading = true);

    try {
      await ClienteAuthApi.activarCuentaCliente(
        dpi: _dpiCtrl.text.trim(),
        email: _emailCtrl.text.trim(),
        tokenActivacion: _tokenActivacion!,
        password: _passCtrl.text,
      );

      if (!mounted) return;

      _tokenActivacion = null;

      _mostrarMensaje(
        '¡Tu cuenta ha sido activada correctamente!',
      );

      Navigator.pushReplacementNamed(context, 'login');
    } catch (e) {
      _mostrarMensaje(
        'Error al activar la cuenta: $e',
        error: true,
      );
    } finally {
      if (mounted) {
        setState(() => _loading = false);
      }
    }
  }

  // ==================================================
  // STEPPER
  // ==================================================

  Future<void> _continuar() async {
    if (_currentStep == 0) {
      await _solicitarCodigo();
    } else if (_currentStep == 1) {
      await _verificarCodigo();
    } else if (_currentStep == 2) {
      await _activarCuenta();
    }
  }

  void _atras() {
    if (_loading) return;

    if (_currentStep == 0) {
      Navigator.pushReplacementNamed(context, 'login');
      return;
    }

    setState(() {
      _currentStep--;
    });
  }

  // ==================================================
  // CAMPO DE CORREO VERIFICADO
  // ==================================================

  Widget _campoCorreoVerificado() {
    return TextFormField(
      key: ValueKey(_emailCtrl.text.trim()),
      initialValue: _emailCtrl.text.trim(),
      readOnly: true,
      enabled: false,
      decoration: InputDecoration(
        labelText: 'Correo registrado en la tienda',
        prefixIcon: const Icon(Icons.email_outlined),
        suffixIcon: const Icon(
          Icons.verified,
          color: Colors.green,
        ),
        helperText:
            'Este es el correo donde recibiste tu código de verificación. '
            'Se utilizará para iniciar sesión.',
        helperMaxLines: 3,
        disabledBorder: OutlineInputBorder(
          borderRadius: BorderRadius.circular(12),
          borderSide: BorderSide(
            color: Colors.grey.shade400,
          ),
        ),
      ),
    );
  }

  // ==================================================
  // INTERFAZ
  // ==================================================

  @override
  Widget build(BuildContext context) {
    return WillPopScope(
      onWillPop: () async {
        _atras();
        return false;
      },
      child: Scaffold(
        appBar: AppBar(
          title: const Text('Activar cuenta de cliente'),
          leading: IconButton(
            icon: const Icon(Icons.arrow_back),
            onPressed: _loading ? null : _atras,
          ),
        ),

        body: AbsorbPointer(
          absorbing: _loading,
          child: Stack(
            children: [
              Stepper(
                currentStep: _currentStep,
                onStepContinue: _continuar,
                onStepCancel: _atras,

                controlsBuilder: (context, details) {
                  return Padding(
                    padding: const EdgeInsets.only(top: 16),
                    child: Row(
                      children: [
                        ElevatedButton(
                          onPressed: _loading
                              ? null
                              : details.onStepContinue,
                          child: _loading
                              ? const SizedBox(
                                  width: 18,
                                  height: 18,
                                  child: CircularProgressIndicator(
                                    strokeWidth: 2,
                                    color: Colors.white,
                                  ),
                                )
                              : Text(
                                  _currentStep == 2
                                      ? 'Activar cuenta'
                                      : 'Siguiente',
                                ),
                        ),
                        const SizedBox(width: 8),
                        TextButton(
                          onPressed: _loading
                              ? null
                              : details.onStepCancel,
                          child: Text(
                            _currentStep == 0
                                ? 'Cancelar'
                                : 'Atrás',
                          ),
                        ),
                      ],
                    ),
                  );
                },

                steps: [
                  // ====================================
                  // PASO 1: VERIFICAR DATOS
                  // ====================================

                  Step(
                    title: const Text('Verificar datos'),
                    subtitle: const Text('DPI y correo registrado'),
                    isActive: _currentStep >= 0,
                    state: _currentStep > 0
                        ? StepState.complete
                        : StepState.indexed,
                    content: Form(
                      key: _formPaso1Key,
                      child: Column(
                        children: [
                          TextFormField(
                            controller: _dpiCtrl,
                            keyboardType: TextInputType.number,
                            maxLength: 13,
                            decoration: const InputDecoration(
                              labelText: 'DPI',
                              hintText: 'Ingresa tu DPI',
                              prefixIcon: Icon(Icons.badge_outlined),
                            ),
                            validator: (value) {
                              if (value == null ||
                                  value.trim().isEmpty) {
                                return 'Ingresa tu DPI';
                              }

                              if (!RegExp(r'^\d{13}$')
                                  .hasMatch(value.trim())) {
                                return 'El DPI debe tener 13 dígitos';
                              }

                              return null;
                            },
                          ),

                          const SizedBox(height: 12),

                          TextFormField(
                            controller: _emailCtrl,
                            keyboardType: TextInputType.emailAddress,
                            decoration: const InputDecoration(
                              labelText: 'Correo registrado en la tienda',
                              hintText: 'ejemplo@gmail.com',
                              prefixIcon: Icon(Icons.email_outlined),
                            ),
                            validator: (value) {
                              if (value == null ||
                                  value.trim().isEmpty) {
                                return 'Ingresa tu correo';
                              }

                              if (!RegExp(
                                r'^[^@\s]+@[^@\s]+\.[^@\s]+$',
                              ).hasMatch(value.trim())) {
                                return 'Correo inválido';
                              }

                              return null;
                            },
                          ),

                          const SizedBox(height: 12),

                          const Text(
                            'Enviaremos un código de verificación '
                            'al correo que tienes registrado en la tienda.',
                            style: TextStyle(
                              fontSize: 12,
                              color: Colors.grey,
                            ),
                          ),
                        ],
                      ),
                    ),
                  ),

                  // ====================================
                  // PASO 2: VERIFICAR CORREO
                  // ====================================

                  Step(
                    title: const Text('Verificar correo'),
                    subtitle: const Text('Código de seis dígitos'),
                    isActive: _currentStep >= 1,
                    state: _currentStep > 1
                        ? StepState.complete
                        : StepState.indexed,
                    content: Form(
                      key: _formPaso2Key,
                      child: Column(
                        crossAxisAlignment:
                            CrossAxisAlignment.stretch,
                        children: [
                          const Icon(
                            Icons.mark_email_read_outlined,
                            size: 65,
                            color: Colors.blue,
                          ),

                          const SizedBox(height: 12),

                          const Text(
                            'Hemos enviado un código de verificación '
                            'a tu correo registrado.',
                            textAlign: TextAlign.center,
                          ),

                          const SizedBox(height: 16),

                          Text(
                            _emailCtrl.text.trim(),
                            textAlign: TextAlign.center,
                            style: const TextStyle(
                              fontWeight: FontWeight.bold,
                            ),
                          ),

                          const SizedBox(height: 20),

                          TextFormField(
                            controller: _codigoCtrl,
                            keyboardType: TextInputType.number,
                            maxLength: 6,
                            textAlign: TextAlign.center,
                            decoration: const InputDecoration(
                              labelText: 'Código de verificación',
                              hintText: '000000',
                              prefixIcon: Icon(Icons.password),
                            ),
                            validator: (value) {
                              if (value == null ||
                                  value.trim().isEmpty) {
                                return 'Ingresa el código recibido';
                              }

                              if (!RegExp(r'^\d{6}$')
                                  .hasMatch(value.trim())) {
                                return 'El código debe tener seis dígitos';
                              }

                              return null;
                            },
                          ),

                          const SizedBox(height: 8),

                          const Text(
                            'El código caduca en cinco minutos. '
                            'Dispones de un máximo de cinco intentos.',
                            textAlign: TextAlign.center,
                            style: TextStyle(
                              fontSize: 12,
                              color: Colors.grey,
                            ),
                          ),
                        ],
                      ),
                    ),
                  ),

                  // ====================================
                  // PASO 3: CREAR CONTRASEÑA
                  // ====================================

                  Step(
                    title: const Text('Crear contraseña'),
                    subtitle: const Text('Finalizar activación'),
                    isActive: _currentStep >= 2,
                    state: StepState.indexed,
                    content: Form(
                      key: _formPaso3Key,
                      child: Column(
                        crossAxisAlignment:
                            CrossAxisAlignment.stretch,
                        children: [
                          const Icon(
                            Icons.verified_user_outlined,
                            size: 60,
                            color: Colors.green,
                          ),

                          const SizedBox(height: 12),

                          const Text(
                            '¡Tu correo ha sido verificado! '
                            'Ahora puedes crear tu contraseña.',
                            textAlign: TextAlign.center,
                          ),

                          const SizedBox(height: 20),

                          // CORREO AUTORELLENADO Y VERIFICADO
                          _campoCorreoVerificado(),

                          const SizedBox(height: 20),

                          TextFormField(
                            controller: _passCtrl,
                            obscureText: true,
                            decoration: const InputDecoration(
                              labelText: 'Contraseña',
                              prefixIcon: Icon(Icons.lock_outline),
                            ),
                            validator: (value) {
                              if (value == null ||
                                  value.length < 8) {
                                return 'La contraseña debe tener al menos 8 caracteres';
                              }

                              return null;
                            },
                          ),

                          const SizedBox(height: 12),

                          TextFormField(
                            controller: _pass2Ctrl,
                            obscureText: true,
                            decoration: const InputDecoration(
                              labelText: 'Repite la contraseña',
                              prefixIcon: Icon(Icons.lock_outline),
                            ),
                            validator: (value) {
                              if (value != _passCtrl.text) {
                                return 'Las contraseñas no coinciden';
                              }

                              return null;
                            },
                          ),

                          const SizedBox(height: 12),

                          const Text(
                            'Tu contraseña se almacenará de forma '
                            'segura utilizando BCrypt.',
                            style: TextStyle(
                              fontSize: 12,
                              color: Colors.grey,
                            ),
                          ),
                        ],
                      ),
                    ),
                  ),
                ],
              ),

              if (_loading)
                const Positioned(
                  top: 0,
                  left: 0,
                  right: 0,
                  child: LinearProgressIndicator(),
                ),
            ],
          ),
        ),
      ),
    );
  }
}
