
import 'package:flutter/material.dart';
import 'package:provider/provider.dart';
import 'package:onesignal_flutter/onesignal_flutter.dart';

import '../providers/usuario_provider.dart';
import '../services/notificaciones_api.dart';
import 'credit_profile_tab.dart';

class HomeScreen extends StatefulWidget {
  const HomeScreen({super.key});

  @override
  State<HomeScreen> createState() => _HomeScreenState();
}

class _HomeScreenState extends State<HomeScreen> {
  @override
  void initState() {
    super.initState();

    // Espera a que el widget tenga contexto y luego sincroniza el ID
    WidgetsBinding.instance.addPostFrameCallback((_) {
      _syncPushId(context);
    });
  }

  // ==========================================
  // SINCRONIZAR ID DE ONESIGNAL
  // ==========================================

  Future<void> _syncPushId(BuildContext context) async {
    try {
      final usuario =
          Provider.of<UsuarioProvider>(context, listen: false).usuario;

      if (usuario == null) return;

      // Obtener ID de suscripción push
      final pushId = OneSignal.User.pushSubscription.id;

      if (pushId == null || pushId.isEmpty) {
        debugPrint("⚠ No hay pushSubscription.id aún.");
        return;
      }

      await NotificacionesApi.registrarPlayer(
        usuarioId: usuario.id,
        playerId: pushId,
      );

      debugPrint("✅ Push ID sincronizado con backend: $pushId");
    } catch (e) {
      debugPrint("❌ Error sincronizando push ID: $e");
    }
  }

  // ==========================================
  // CONSTRUIR PANTALLA
  // ==========================================

  @override
  Widget build(BuildContext context) {
    final usuario = Provider.of<UsuarioProvider>(context).usuario;

    return Scaffold(
      appBar: AppBar(
        backgroundColor: Colors.deepPurple,
        title: const Text(
          "Inicio",
          style: TextStyle(
            color: Colors.white,
            fontSize: 26,
            fontWeight: FontWeight.bold,
          ),
        ),
        actions: [
          IconButton(
            icon: const Icon(Icons.logout, color: Colors.white),
            tooltip: 'Cerrar sesión',
            onPressed: () {
              Provider.of<UsuarioProvider>(
                context,
                listen: false,
              ).logout();

              Navigator.pushReplacementNamed(context, 'login');
            },
          ),
        ],
      ),

      // ==========================================
      // CUERPO DE LA PANTALLA
      // ==========================================

      body: SafeArea(
        child: usuario == null
            ? const Center(
                child: Text(
                  "No se encontró información del usuario",
                ),
              )
            : SingleChildScrollView(
                physics: const BouncingScrollPhysics(),
                padding: const EdgeInsets.only(
                  top: 30,
                  left: 16,
                  right: 16,
                  bottom: 24,
                ),

                // Ahora el contenido puede desplazarse
                child: Column(
                  mainAxisSize: MainAxisSize.min,
                  crossAxisAlignment: CrossAxisAlignment.center,
                  children: [
                    // ==================================
                    // BIENVENIDA
                    // ==================================

                    Text(
                      "Bienvenid@ ${usuario.nombre} ${usuario.apellido} 👋",
                      textAlign: TextAlign.center,
                      style: const TextStyle(
                        fontSize: 28,
                        fontWeight: FontWeight.bold,
                        color: Colors.deepPurple,
                      ),
                    ),

                    const SizedBox(height: 8),

                    Text(
                      'DPI: ${usuario.dpi}',
                      style: const TextStyle(
                        fontSize: 16,
                        color: Colors.black87,
                      ),
                    ),

                    const SizedBox(height: 24),
                    const Divider(),
                    const SizedBox(height: 16),

                    // ==================================
                    // BOTÓN CLIENTES
                    // ==================================

                    SizedBox(
                      width: double.infinity,
                      child: ElevatedButton.icon(
                        icon: const Icon(Icons.people),
                        label: const Text(
                          'Mis clientes',
                          style: TextStyle(
                            fontSize: 16,
                            fontWeight: FontWeight.bold,
                          ),
                        ),
                        style: ElevatedButton.styleFrom(
                          backgroundColor: Colors.deepPurple,
                          foregroundColor: Colors.white,
                          padding: const EdgeInsets.symmetric(
                            vertical: 14,
                          ),
                          shape: RoundedRectangleBorder(
                            borderRadius: BorderRadius.circular(10),
                          ),
                        ),
                        onPressed: () {
                          Navigator.pushNamed(context, 'clientes');
                        },
                      ),
                    ),

                    const SizedBox(height: 12),

                    // ==================================
                    // BOTÓN DEUDAS
                    // ==================================

                    SizedBox(
                      width: double.infinity,
                      child: ElevatedButton.icon(
                        icon: const Icon(Icons.attach_money, size: 25),
                        label: const Text(
                          'Deudas',
                          style: TextStyle(
                            fontSize: 16,
                            fontWeight: FontWeight.bold,
                          ),
                        ),
                        style: ElevatedButton.styleFrom(
                          backgroundColor: Colors.red,
                          foregroundColor: Colors.white,
                          padding: const EdgeInsets.symmetric(
                            vertical: 14,
                          ),
                          shape: RoundedRectangleBorder(
                            borderRadius: BorderRadius.circular(10),
                          ),
                        ),
                        onPressed: () {
                          Navigator.pushNamed(context, 'deudas_home');
                        },
                      ),
                    ),

                    const SizedBox(height: 12),

                    // ==================================
                    // BOTÓN ITEMS
                    // ==================================

                    SizedBox(
                      width: double.infinity,
                      child: ElevatedButton.icon(
                        icon: const Icon(Icons.inventory_2),
                        label: const Text(
                          'Mis Items',
                          style: TextStyle(
                            fontSize: 16,
                            fontWeight: FontWeight.bold,
                          ),
                        ),
                        style: ElevatedButton.styleFrom(
                          backgroundColor:
                              const Color.fromARGB(255, 195, 104, 13),
                          foregroundColor: Colors.white,
                          padding: const EdgeInsets.symmetric(
                            vertical: 14,
                          ),
                          shape: RoundedRectangleBorder(
                            borderRadius: BorderRadius.circular(10),
                          ),
                        ),
                        onPressed: () {
                          Navigator.pushNamed(context, 'items');
                        },
                      ),
                    ),

                    const SizedBox(height: 12),

                    // ==================================
                    // BOTÓN PERFIL CREDITICIO
                    // ==================================

                    SizedBox(
                      width: double.infinity,
                      child: ElevatedButton.icon(
                        icon: const Icon(Icons.assessment, size: 22),
                        label: const Text(
                          'Perfil Crediticio',
                          style: TextStyle(
                            fontSize: 16,
                            fontWeight: FontWeight.bold,
                          ),
                        ),
                        style: ElevatedButton.styleFrom(
                          backgroundColor:
                              const Color.fromARGB(255, 14, 135, 28),
                          foregroundColor: Colors.white,
                          padding: const EdgeInsets.symmetric(
                            vertical: 14,
                          ),
                          shape: RoundedRectangleBorder(
                            borderRadius: BorderRadius.circular(10),
                          ),
                        ),
                        onPressed: () {
                          Navigator.push(
                            context,
                            MaterialPageRoute(
                              builder: (_) => CreditProfileTab(
                                usuarioId: usuario.id,
                              ),
                            ),
                          );
                        },
                      ),
                    ),

                    const SizedBox(height: 12),

                    // ==================================
                    // BOTÓN BEST SELLERS
                    // ==================================

                    SizedBox(
                      width: double.infinity,
                      child: ElevatedButton.icon(
                        icon: const Icon(Icons.star, size: 22),
                        label: const Text(
                          'Best Sellers',
                          style: TextStyle(
                            fontSize: 16,
                            fontWeight: FontWeight.bold,
                          ),
                        ),
                        style: ElevatedButton.styleFrom(
                          backgroundColor:
                              const Color.fromARGB(255, 214, 183, 4),
                          foregroundColor: Colors.white,
                          padding: const EdgeInsets.symmetric(
                            vertical: 14,
                          ),
                          shape: RoundedRectangleBorder(
                            borderRadius: BorderRadius.circular(10),
                          ),
                        ),
                        onPressed: () {
                          Navigator.pushNamed(context, 'best_sellers');
                        },
                      ),
                    ),

                    const SizedBox(height: 12),

                    // ==================================
                    // BOTÓN DASHBOARD
                    // ==================================

                    SizedBox(
                      width: double.infinity,
                      child: ElevatedButton.icon(
                        icon: const Icon(Icons.dashboard, size: 22),
                        label: const Text(
                          'Dashboard',
                          style: TextStyle(
                            fontSize: 16,
                            fontWeight: FontWeight.bold,
                          ),
                        ),
                        style: ElevatedButton.styleFrom(
                          backgroundColor:
                              const Color.fromARGB(255, 19, 13, 135),
                          foregroundColor: Colors.white,
                          padding: const EdgeInsets.symmetric(
                            vertical: 14,
                          ),
                          shape: RoundedRectangleBorder(
                            borderRadius: BorderRadius.circular(10),
                          ),
                        ),
                        onPressed: () {
                          Navigator.pushNamed(context, 'dashboard');
                        },
                      ),
                    ),
                  ],
                ),
              ),
      ),
    );
  }
}
