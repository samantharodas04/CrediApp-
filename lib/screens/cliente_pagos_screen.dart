import 'package:flutter/material.dart';
import '../services/deudas_api.dart';

class ClientePagosScreen extends StatefulWidget {
  final int deudaId;
  final double montoTotal;
  final double saldo;

  const ClientePagosScreen({
    super.key,
    required this.deudaId,
    required this.montoTotal,
    required this.saldo,
  });

  @override
  State<ClientePagosScreen> createState() => _ClientePagosScreenState();
}

class _ClientePagosScreenState extends State<ClientePagosScreen> {
  bool _loading = true;
  String? _error;
  List<Map<String, dynamic>> _pagos = [];

  @override
  void initState() {
    super.initState();
    _cargarPagos();
  }

  Future<void> _cargarPagos() async {
    setState(() {
      _loading = true;
      _error = null;
    });

    try {
      final data = await DeudasApi.pagosDeDeuda(widget.deudaId);
      setState(() {
        _pagos = data;
      });
    } catch (e) {
      setState(() {
        _error = 'Error al cargar pagos: $e';
      });
    } finally {
      if (mounted) setState(() => _loading = false);
    }
  }

  Future<void> _mostrarDetallePago(Map<String, dynamic> pago) async {
    final double monto = (pago['monto'] as num?)?.toDouble() ?? 0.0;
    final String fecha =
        (pago['fecha'] ?? pago['fechaPago'] ?? '').toString();
    final String nota =
        (pago['nota'] ?? pago['comentario'] ?? '').toString();

    await showDialog<void>(
      context: context,
      builder: (_) => AlertDialog(
        title: const Text("Detalle del pago"),
        content: Column(
          mainAxisSize: MainAxisSize.min,
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Text("Monto: Q${monto.toStringAsFixed(2)}"),
            if (fecha.isNotEmpty) Text("Fecha: $fecha"),
            if (nota.isNotEmpty) ...[
              const SizedBox(height: 4),
              Text("Nota: $nota"),
            ],
          ],
        ),
        actions: [
          TextButton(
            onPressed: () => Navigator.pop(context),
            child: const Text("Cerrar"),
          ),
        ],
      ),
    );
  }

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      backgroundColor: const Color(0xfffbefff),
      appBar: AppBar(
        backgroundColor: Colors.deepPurple,
        title: const Text(
          'Historial de pagos',
          style: TextStyle(color: Colors.white),
        ),
        iconTheme: const IconThemeData(color: Colors.white),
      ),
      body: Column(
        children: [
          const SizedBox(height: 12),
          Padding(
            padding: const EdgeInsets.symmetric(horizontal: 16),
            child: Row(
              mainAxisAlignment: MainAxisAlignment.spaceBetween,
              children: [
                Text(
                  'Monto: Q.${widget.montoTotal.toStringAsFixed(2)}',
                  style: const TextStyle(
                    fontWeight: FontWeight.bold,
                    fontSize: 15,
                  ),
                ),
                Text(
                  'Saldo: Q.${widget.saldo.toStringAsFixed(2)}',
                  style: const TextStyle(
                    fontWeight: FontWeight.bold,
                    fontSize: 15,
                  ),
                ),
              ],
            ),
          ),
          const SizedBox(height: 8),
          const Divider(),
          Expanded(
            child: _loading
                ? const Center(child: CircularProgressIndicator())
                : _error != null
                    ? Center(
                        child: Padding(
                          padding: const EdgeInsets.all(16),
                          child: Text(
                            _error!,
                            textAlign: TextAlign.center,
                            style: const TextStyle(color: Colors.red),
                          ),
                        ),
                      )
                    : _pagos.isEmpty
                        ? const Center(
                            child: Text('No hay pagos registrados.'),
                          )
                        : ListView.builder(
                            padding: const EdgeInsets.all(12),
                            itemCount: _pagos.length,
                            itemBuilder: (context, index) {
                              final p = _pagos[index];
                              final monto =
                                  (p['monto'] as num?)?.toDouble() ?? 0.0;
                              final fecha =
                                  (p['fecha'] ?? p['fechaPago'] ?? '') as String;
                              final nota =
                                  (p['nota'] ?? p['comentario'] ?? '') as String;

                              return Card(
                                elevation: 1,
                                margin: const EdgeInsets.only(bottom: 8),
                                child: ListTile(
                                  leading: const Icon(Icons.payments),
                                  title: Text('Q.${monto.toStringAsFixed(2)}'),
                                  subtitle: Column(
                                    crossAxisAlignment:
                                        CrossAxisAlignment.start,
                                    children: [
                                      if (fecha.isNotEmpty)
                                        Text(
                                          fecha,
                                          style: const TextStyle(
                                            fontSize: 12,
                                            color: Colors.black54,
                                          ),
                                        ),
                                      if (nota.isNotEmpty)
                                        Text(
                                          nota,
                                          style:
                                              const TextStyle(fontSize: 12),
                                        ),
                                    ],
                                  ),
                                  // Al tocar el pago, mostramos el detalle del pago
                                  onTap: () => _mostrarDetallePago(p),
                                ),
                              );
                            },
                          ),
          ),
        ],
      ),
    );
  }
}
