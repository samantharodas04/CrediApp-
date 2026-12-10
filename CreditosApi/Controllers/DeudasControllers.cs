
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using CreditosApi.Data;
using CreditosApi.Models;
using CreditosApi.Models.DTOs;

namespace CreditosApi.Controllers
{
    public class BestSellerDto
    {
        public int ItemId { get; set; }
        public string ItemNombre { get; set; } = "";
        public int CantidadVendida { get; set; }
        public decimal MontoTotal { get; set; }
    }

    public class DeudorResumenDto
    {
        public int ClienteId { get; set; }
        public string Nombre { get; set; } = "";
        public decimal Total { get; set; }
        public int CantidadDeudas { get; set; }
        public DateTime? UltimaFecha { get; set; }
    }

    public class CrearPagoDto
    {
        public decimal Monto { get; set; }
        public string? Nota { get; set; }
        public int UsuarioId { get; set; }
    }

    public class PagoDto
    {
        public int Id { get; set; }
        public decimal Monto { get; set; }
        public DateTime Fecha { get; set; }
        public string? Nota { get; set; }
    }

    [ApiController]
    [Route("api/[controller]")]
    public class DeudasController : ControllerBase
    {
        private readonly AppDbContext _context;

        public DeudasController(AppDbContext context)
        {
            _context = context;
        }

        // ======================================================
        // IDENTIDAD: OBTENER CLIENTES RELACIONADOS
        // ======================================================

        // Busca todos los registros de una misma persona
        // utilizando el DPI como identificador común.
        private async Task<List<int>> ObtenerClientesRelacionados(
            int clienteId)
        {
            var cliente = await _context.Clientes
                .AsNoTracking()
                .FirstOrDefaultAsync(c => c.Id == clienteId);

            if (cliente == null)
                return new List<int>();

            var dpi = cliente.Dpi.Trim();

            return await _context.Clientes
                .AsNoTracking()
                .Where(c => c.Dpi == dpi)
                .Select(c => c.Id)
                .ToListAsync();
        }

        // ======================================================
        // PAGOS
        // ======================================================

        [HttpPost("{deudaId:int}/pagos")]
        public async Task<IActionResult> RegistrarPago(
            int deudaId,
            [FromBody] CrearPagoDto dto)
        {
            if (dto == null)
                return BadRequest("Los datos del pago son obligatorios.");

            if (dto.Monto <= 0)
                return BadRequest("El monto debe ser mayor que 0.");

            await using var transaction =
                await _context.Database.BeginTransactionAsync(
                    System.Data.IsolationLevel.Serializable);

            try
            {
                var deuda = await _context.Deudas
                    .Include(d => d.Pagos)
                    .FirstOrDefaultAsync(d => d.Id == deudaId);

                if (deuda == null)
                {
                    await transaction.RollbackAsync();
                    return NotFound("Deuda no existe.");
                }

                var totalPagosActuales =
                    deuda.Pagos.Sum(p => p.Monto);

                var saldoActual =
                    (decimal)deuda.Monto - totalPagosActuales;

                if (dto.Monto > saldoActual)
                {
                    await transaction.RollbackAsync();
                    return BadRequest("El pago excede el saldo.");
                }

                var pago = new Pago
                {
                    DeudaId = deudaId,
                    Monto = dto.Monto,
                    Nota = dto.Nota,
                    Fecha = DateTime.Now,
                    UsuarioId = dto.UsuarioId
                };

                _context.Pagos.Add(pago);

                var totalPagos =
                    totalPagosActuales + dto.Monto;

                var nuevoSaldo =
                    (decimal)deuda.Monto - totalPagos;

                if (nuevoSaldo <= 0 && deuda.FechaPagada == null)
                {
                    deuda.FechaPagada = DateTime.Now;
                }

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();

                return Ok(new
                {
                    deudaId = deuda.Id,
                    monto = deuda.Monto,
                    totalPagos,
                    saldo = nuevoSaldo,
                    estaPagada = nuevoSaldo <= 0,
                    fechaPagada = deuda.FechaPagada
                });
            }
            catch (Exception)
            {
                await transaction.RollbackAsync();

                return StatusCode(
                    StatusCodes.Status500InternalServerError,
                    "No se pudo registrar el pago. No se confirmaron los cambios.");
            }
        }

        [HttpGet("{deudaId:int}/pagos")]
        public async Task<IActionResult> ListarPagos(int deudaId)
        {
            var pagos = await _context.Pagos
                .Where(p => p.DeudaId == deudaId)
                .OrderByDescending(p => p.Fecha)
                .Select(p => new PagoDto
                {
                    Id = p.Id,
                    Monto = p.Monto,
                    Fecha = p.Fecha,
                    Nota = p.Nota
                })
                .ToListAsync();

            return Ok(pagos);
        }

        // ======================================================
        // DEUDORES (HOME TENDERO)
        // ======================================================

        [HttpGet("deudores")]
        public async Task<IActionResult> GetDeudores(
            [FromQuery] int usuarioId)
        {
            var query = await _context.Deudas
                .Where(d => d.UsuarioId == usuarioId)
                .GroupJoin(
                    _context.Pagos,
                    d => d.Id,
                    p => p.DeudaId,
                    (d, pagos) => new { d, pagos })
                .Join(
                    _context.Clientes,
                    x => x.d.ClienteId,
                    c => c.Id,
                    (x, c) => new { x.d, x.pagos, c })
                .GroupBy(g => new
                {
                    g.c.Id,
                    g.c.Nombre
                })
                .Select(g => new
                {
                    ClienteId = g.Key.Id,
                    Nombre = g.Key.Nombre,
                    TotalDeudas = g.Sum(z => (decimal)z.d.Monto),
                    TotalPagos = g.Sum(
                        z => z.pagos.Sum(p => p.Monto)),
                    CantidadDeudas = g.Count(),
                    UltimaFecha = g.Max(
                        z => (DateTime?)z.d.FechaCreacion)
                })
                .Select(r => new
                {
                    r.ClienteId,
                    r.Nombre,
                    Total = r.TotalDeudas - r.TotalPagos,
                    r.CantidadDeudas,
                    r.UltimaFecha
                })
                .Where(r => r.Total > 0)
                .OrderByDescending(r => r.Total)
                .ToListAsync();

            return Ok(query);
        }

        // ======================================================
        // CREAR DEUDA
        // ======================================================

        [HttpPost]
        public async Task<IActionResult> Crear(
            [FromBody] CrearDeudaDto dto)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            var usuario = await _context.Usuarios.FindAsync(dto.UsuarioId);
            var cliente = await _context.Clientes.FindAsync(dto.ClienteId);

            if (usuario == null || cliente == null)
                return BadRequest("Cliente o usuario inválido.");

            // Un tendero solamente puede crear deudas
            // para clientes registrados en su propia tienda.
            if (cliente.UsuarioId != dto.UsuarioId)
            {
                return BadRequest(
                    "El cliente no pertenece a esta tienda.");
            }

            var deuda = new Deuda
            {
                UsuarioId = dto.UsuarioId,
                ClienteId = dto.ClienteId,
                FechaCreacion = DateTime.Now,
                FechaLimite = dto.FechaLimite ?? DateTime.Now,
                Monto = 0
            };

            if (cliente.ClienteCuentaActiva)
            {
                deuda.AprobadaPorCliente = false;
            }
            else
            {
                deuda.AprobadaPorCliente = null;
            }

            decimal total = 0m;

            if (dto.Detalles != null && dto.Detalles.Count > 0)
            {
                var itemIds = dto.Detalles
                    .Select(d => d.ItemId)
                    .Distinct()
                    .ToList();

                var items = await _context.Items
                    .Where(i =>
                        itemIds.Contains(i.Id) &&
                        i.UsuarioId == dto.UsuarioId)
                    .ToDictionaryAsync(i => i.Id);

                foreach (var det in dto.Detalles)
                {
                    if (det.Cantidad <= 0)
                    {
                        return BadRequest(
                            "La cantidad debe ser mayor que cero.");
                    }

                    if (!items.TryGetValue(det.ItemId, out var it))
                    {
                        return BadRequest(
                            $"Item {det.ItemId} no existe, está inactivo o no pertenece a esta tienda.");
                    }

                    var dd = new DeudaDetalle
                    {
                        ItemId = it.Id,
                        ItemNombre = it.Nombre,
                        PrecioUnitario = (decimal)it.Precio,
                        Cantidad = det.Cantidad
                    };

                    deuda.Detalles.Add(dd);

                    total +=
                        dd.PrecioUnitario * dd.Cantidad;
                }

                deuda.Monto = total;
            }
            else
            {
                if (dto.Monto == null || dto.Monto.Value <= 0)
                {
                    return BadRequest(
                        "El monto debe ser mayor que cero si no envías detalles.");
                }

                deuda.Monto = (decimal)dto.Monto.Value;
            }

            _context.Deudas.Add(deuda);

            await _context.SaveChangesAsync();

            return Ok(new
            {
                deuda.Id,
                deuda.Monto,
                deuda.FechaCreacion,
                deuda.FechaLimite,
                deuda.ClienteId,
                deuda.UsuarioId,
                deuda.AprobadaPorCliente,
                deuda.FechaAprobacionCliente,
                Detalles = deuda.Detalles.Select(d => new
                {
                    d.Id,
                    d.ItemId,
                    itemNombre = d.ItemNombre,
                    d.Cantidad,
                    d.PrecioUnitario
                })
            });
        }

        // ======================================================
        // HISTORIAL POR CLIENTE
        // TODAS LAS TIENDAS DE LA MISMA PERSONA
        // ======================================================

        [HttpGet("historial/{clienteId:int}")]
        public async Task<IActionResult> HistorialPorCliente(
            int clienteId,
            [FromQuery] int? usuarioId)
        {
            var clienteIds =
                await ObtenerClientesRelacionados(clienteId);

            if (!clienteIds.Any())
            {
                return NotFound(
                    "No se encontraron registros del cliente.");
            }

            var query = _context.Deudas
                .AsNoTracking()
                .Where(d => clienteIds.Contains(d.ClienteId));

            // Si se especifica usuarioId, se filtra por esa tienda.
            // Si no, se muestran todas las tiendas.
            if (usuarioId.HasValue)
            {
                query = query.Where(
                    d => d.UsuarioId == usuarioId.Value);
            }

            // Las deudas pendientes de aprobación no aparecen
            // en el historial hasta que sean aprobadas.
            query = query.Where(
                d => d.AprobadaPorCliente != false);

            var deudas = await query
                .GroupJoin(
                    _context.Pagos,
                    d => d.Id,
                    p => p.DeudaId,
                    (d, pagos) => new { d, pagos })
                .OrderByDescending(x => x.d.FechaCreacion)
                .Select(x => new
                {
                    x.d.Id,
                    x.d.Monto,
                    x.d.FechaCreacion,
                    x.d.FechaLimite,
                    x.d.ClienteId,
                    x.d.UsuarioId,

                    nombreTienda = x.d.Usuario != null
                        ? x.d.Usuario.NombreTienda
                        : "Tienda no registrada",

                    detalles = x.d.Detalles.Select(dd => new
                    {
                        dd.Id,
                        dd.ItemId,
                        itemNombre = dd.ItemNombre,
                        dd.Cantidad,
                        dd.PrecioUnitario
                    }),

                    

                    totalPagos = x.pagos.Sum(p => p.Monto),

                    saldo = (decimal)x.d.Monto -
                            x.pagos.Sum(p => p.Monto)
                })
                .ToListAsync();

            return Ok(deudas);
        }

        // ======================================================
        // DEUDAS PENDIENTES DE APROBACIÓN
        // TODAS LAS TIENDAS DE LA MISMA PERSONA
        // ======================================================

        [HttpGet("pendientes/{clienteId:int}")]
        public async Task<IActionResult> DeudasPendientesCliente(
            int clienteId)
        {
            var clienteIds =
                await ObtenerClientesRelacionados(clienteId);

            if (!clienteIds.Any())
            {
                return NotFound(
                    "No se encontraron registros del cliente.");
            }

            var deudas = await _context.Deudas
                .AsNoTracking()
                .Where(d =>
                    clienteIds.Contains(d.ClienteId) &&
                    d.AprobadaPorCliente == false)
                .GroupJoin(
                    _context.Pagos,
                    d => d.Id,
                    p => p.DeudaId,
                    (d, pagos) => new { d, pagos })
                .OrderByDescending(x => x.d.FechaCreacion)
                .Select(x => new
                {
                    x.d.Id,
                    x.d.Monto,
                    x.d.FechaCreacion,
                    x.d.FechaLimite,
                    x.d.ClienteId,
                    x.d.UsuarioId,

                    nombreTienda = x.d.Usuario != null
                        ? x.d.Usuario.NombreTienda
                        : "Tienda no registrada",

                    detalles = x.d.Detalles.Select(dd => new
                    {
                        dd.Id,
                        dd.ItemId,
                        itemNombre = dd.ItemNombre,
                        dd.Cantidad,
                        dd.PrecioUnitario
                    }),

                    totalPagos = x.pagos.Sum(p => p.Monto),

                    saldo = (decimal)x.d.Monto -
                            x.pagos.Sum(p => p.Monto)
                })
                .ToListAsync();

            return Ok(deudas);
        }

        // ======================================================
        // APROBAR DEUDA
        // ======================================================

        [HttpPost("aprobar-cliente/{id:int}")]
        public async Task<IActionResult> AprobarDeudaCliente(int id)
        {
            var deuda = await _context.Deudas.FindAsync(id);

            if (deuda == null)
                return NotFound("Deuda no encontrada.");

            if (deuda.AprobadaPorCliente == true)
                return BadRequest("La deuda ya estaba aprobada.");

            if (deuda.AprobadaPorCliente == null)
            {
                return BadRequest(
                    "Esta deuda no requiere aprobación del cliente.");
            }

            deuda.AprobadaPorCliente = true;
            deuda.FechaAprobacionCliente = DateTime.Now;

            await _context.SaveChangesAsync();

            return Ok(new
            {
                message = "Deuda aprobada correctamente."
            });
        }

        // ======================================================
        // RECHAZAR DEUDA
        // ======================================================

        [HttpPost("rechazar-cliente/{id:int}")]
        public async Task<IActionResult> RechazarDeudaCliente(int id)
        {
            var deuda = await _context.Deudas.FindAsync(id);

            if (deuda == null)
                return NotFound("Deuda no encontrada.");

            if (deuda.AprobadaPorCliente == true)
            {
                return BadRequest(
                    "No se puede rechazar, ya estaba aprobada.");
            }

            if (deuda.AprobadaPorCliente == null)
            {
                return BadRequest(
                    "Esta deuda no requiere aprobación del cliente.");
            }

            _context.Deudas.Remove(deuda);

            await _context.SaveChangesAsync();

            return Ok(new
            {
                message = "Deuda rechazada y eliminada."
            });
        }

        // ======================================================
        // BEST SELLERS
        // ======================================================

        [HttpGet("best-sellers")]
        public async Task<IActionResult> GetBestSellers(
            [FromQuery] int usuarioId,
            [FromQuery] DateTime? from,
            [FromQuery] DateTime? to,
            [FromQuery] int top = 5)
        {
            var deudas = _context.Deudas
                .Where(d => d.UsuarioId == usuarioId);

            if (from.HasValue)
            {
                deudas = deudas.Where(
                    d => d.FechaCreacion >= from.Value);
            }

            if (to.HasValue)
            {
                deudas = deudas.Where(
                    d => d.FechaCreacion <= to.Value);
            }

            var q = deudas
                .SelectMany(d => d.Detalles.Select(dd => new
                {
                    dd.ItemId,
                    dd.ItemNombre,
                    dd.Cantidad,
                    dd.PrecioUnitario
                }));

            var result = await q
                .GroupBy(x => new
                {
                    x.ItemId,
                    x.ItemNombre
                })
                .Select(g => new BestSellerDto
                {
                    ItemId = g.Key.ItemId ?? 0,
                    ItemNombre = g.Key.ItemNombre,
                    CantidadVendida = g.Sum(z => z.Cantidad),
                    MontoTotal = g.Sum(
                        z => z.PrecioUnitario * z.Cantidad)
                })
                .OrderByDescending(r => r.CantidadVendida)
                .ThenByDescending(r => r.MontoTotal)
                .Take(Math.Clamp(top, 1, 50))
                .ToListAsync();

            return Ok(result);
        }

        // ======================================================
        // RESUMEN DEL DASHBOARD
        // ======================================================

        [HttpGet("resumen")]
        public async Task<IActionResult> GetDashboardResumen(
            [FromQuery] int usuarioId,
            [FromQuery] DateTime? startDate,
            [FromQuery] DateTime? endDate)
        {
            var deudasQ = _context.Deudas
                .AsNoTracking()
                .Where(d => d.UsuarioId == usuarioId);

            if (startDate.HasValue)
            {
                deudasQ = deudasQ.Where(
                    d => d.FechaCreacion >= startDate.Value);
            }

            if (endDate.HasValue)
            {
                deudasQ = deudasQ.Where(
                    d => d.FechaCreacion <= endDate.Value);
            }

            var ventasTotales =
                await deudasQ.SumAsync(d => (decimal)d.Monto);

            var saldosQ =
                from d in _context.Deudas.AsNoTracking()
                where d.UsuarioId == usuarioId
                      && (!startDate.HasValue ||
                          d.FechaCreacion >= startDate.Value)
                      && (!endDate.HasValue ||
                          d.FechaCreacion <= endDate.Value)
                join p in _context.Pagos.AsNoTracking()
                    on d.Id equals p.DeudaId into gp
                select new
                {
                    Saldo = (decimal)d.Monto -
                            gp.Sum(x => x.Monto)
                };

            var saldoPendiente = await saldosQ
                .Where(x => x.Saldo > 0m)
                .SumAsync(x => (decimal?)x.Saldo) ?? 0m;

            var detallesQ = _context.DeudaDetalles
                .AsNoTracking()
                .Include(dd => dd.Deuda)
                .Where(dd => dd.Deuda.UsuarioId == usuarioId);

            if (startDate.HasValue)
            {
                detallesQ = detallesQ.Where(
                    dd => dd.Deuda.FechaCreacion >= startDate.Value);
            }

            if (endDate.HasValue)
            {
                detallesQ = detallesQ.Where(
                    dd => dd.Deuda.FechaCreacion <= endDate.Value);
            }

            var top1 = await detallesQ
                .GroupBy(dd => new
                {
                    dd.ItemId,
                    dd.ItemNombre
                })
                .Select(g => new
                {
                    Nombre = g.Key.ItemNombre,
                    Cantidad = g.Sum(x => x.Cantidad),
                    Monto = g.Sum(
                        x => x.PrecioUnitario * x.Cantidad)
                })
                .OrderByDescending(x => x.Cantidad)
                .ThenByDescending(x => x.Monto)
                .FirstOrDefaultAsync();

            var dto = new DashboardResumenDto
            {
                VentasTotales = ventasTotales,
                SaldoPendiente = saldoPendiente,
                TopItemNombre = top1?.Nombre,
                TopItemCantidad = top1?.Cantidad,
                TopItemMonto = top1?.Monto
            };

            return Ok(dto);
        }
    }
}
