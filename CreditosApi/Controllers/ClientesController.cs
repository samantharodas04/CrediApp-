
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;

using CreditosApi.Data;
using CreditosApi.Models;

using System;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;

namespace CreditosApi.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize(Roles = "Propietario")]
    public class ClientesController : ControllerBase
    {
        private readonly AppDbContext _context;

        public ClientesController(AppDbContext context)
        {
            _context = context;
        }

        // ==========================================
        // OBTENER ID DEL PROPIETARIO DESDE EL JWT
        // ==========================================

        private bool TryGetUsuarioId(out int usuarioId)
        {
            var claim = User.FindFirst(
                ClaimTypes.NameIdentifier
            )?.Value;

            return int.TryParse(claim, out usuarioId);
        }

        // ==========================================
        // LISTAR CLIENTES
        // GET: api/clientes/{usuarioId}
        // ==========================================

        [HttpGet("{usuarioId:int}")]
        public async Task<IActionResult> GetClientes(int usuarioId)
        {
            if (!TryGetUsuarioId(out int propietarioId))
                return Unauthorized();

            // No permitir consultar otra tienda
            if (usuarioId != propietarioId)
                return Forbid();

            var clientes = await _context.Clientes
                .Where(c => c.UsuarioId == propietarioId)
                .OrderBy(c => c.Nombre)
                .ToListAsync();

            return Ok(clientes);
        }

        // ==========================================
        // CREAR CLIENTE
        // POST: api/clientes
        // ==========================================

        [HttpPost]
        public async Task<IActionResult> Crear(
            [FromBody] Cliente cliente)
        {
            if (!TryGetUsuarioId(out int propietarioId))
                return Unauthorized();

            if (cliente == null)
                return BadRequest("Cliente inválido.");

            try
            {
                // Crear únicamente con los campos permitidos.
                // Nunca confiar en UsuarioId enviado por Flutter.
                var nuevoCliente = new Cliente
                {
                    Dpi = cliente.Dpi,
                    Nombre = cliente.Nombre,
                    Email = cliente.Email,
                    Telefono = cliente.Telefono,
                    FechaRegistro = DateTime.Now,
                    UsuarioId = propietarioId,
                    ClienteCuentaActiva = false
                };

                _context.Clientes.Add(nuevoCliente);

                await _context.SaveChangesAsync();

                return Ok(new
                {
                    message = "Cliente creado correctamente.",
                    clienteId = nuevoCliente.Id
                });
            }
            catch (DbUpdateException ex)
            {
                if (ex.InnerException?.Message.Contains(
                    "UQ_Cliente_Dpi_Usuario") == true)
                {
                    return BadRequest(
                        "Ya existe un cliente con ese DPI para este usuario."
                    );
                }

                return BadRequest("Error al crear cliente.");
            }
        }

        // ==========================================
        // ACTUALIZAR CLIENTE
        // PUT: api/clientes/{id}
        // ==========================================

        [HttpPut("{id:int}")]
        public async Task<IActionResult> Actualizar(
            int id,
            [FromBody] Cliente cliente)
        {
            if (!TryGetUsuarioId(out int propietarioId))
                return Unauthorized();

            var existente = await _context.Clientes
                .FirstOrDefaultAsync(c =>
                    c.Id == id &&
                    c.UsuarioId == propietarioId
                );

            if (existente == null)
                return NotFound("Cliente no encontrado.");

            existente.Dpi = cliente.Dpi;
            existente.Nombre = cliente.Nombre;
            existente.Email = cliente.Email;
            existente.Telefono = cliente.Telefono;

            try
            {
                await _context.SaveChangesAsync();

                return Content(
                    "Cliente actualizado correctamente.",
                    "text/plain"
                );
            }
            catch (DbUpdateException ex)
            {
                if (ex.InnerException?.Message.Contains(
                    "UQ_Cliente_Dpi_Usuario") == true)
                {
                    return BadRequest(
                        "Ya existe un cliente con ese DPI para este usuario."
                    );
                }

                return BadRequest("Error al actualizar cliente.");
            }
        }

        // ==========================================
        // ELIMINAR CLIENTE
        // DELETE: api/clientes/{id}
        // ==========================================

        [HttpDelete("{id:int}")]
        public async Task<IActionResult> Eliminar(int id)
        {
            if (!TryGetUsuarioId(out int propietarioId))
                return Unauthorized();

            var cliente = await _context.Clientes
                .FirstOrDefaultAsync(c =>
                    c.Id == id &&
                    c.UsuarioId == propietarioId
                );

            if (cliente == null)
                return NotFound("Cliente no encontrado.");

            _context.Clientes.Remove(cliente);

            await _context.SaveChangesAsync();

            return Content(
                "Cliente eliminado correctamente.",
                "text/plain"
            );
        }

        // ==========================================
        // PERFIL CREDITICIO
        // GET: api/clientes/{clienteId}/score?usuarioId=123
        // ==========================================

        [HttpGet("{clienteId:int}/score")]
        public async Task<IActionResult> GetScore(
            int clienteId,
            [FromQuery] int usuarioId)
        {
            if (!TryGetUsuarioId(out int propietarioId))
                return Unauthorized();

            // Comprobar que el usuario solicitado
            // corresponde al propietario autenticado.
            if (usuarioId != propietarioId)
                return Forbid();

            // Comprobar que el cliente pertenece a la tienda.
            var clienteExiste = await _context.Clientes
                .AnyAsync(c =>
                    c.Id == clienteId &&
                    c.UsuarioId == propietarioId
                );

            if (!clienteExiste)
                return NotFound("Cliente no encontrado.");

            var deudas = await _context.Deudas
                .Include(d => d.Pagos)
                .Where(d =>
                    d.ClienteId == clienteId &&
                    d.UsuarioId == propietarioId
                )
                .ToListAsync();

            if (deudas.Count == 0)
            {
                return Ok(new
                {
                    clienteId,
                    totalDeudas = 0,
                    deudasPagadas = 0,
                    deudasPagadasATiempo = 0,
                    montoActivo = 0m,
                    montoVencido = 0m,
                    pagosUltimos90Dias = 0,
                    diasDesdeUltimoAtraso = 9999,
                    score = 95.0,
                    tier = "Excelente"
                });
            }

            var totalDeudas = deudas.Count;

            decimal SumPagos(Deuda d) =>
                d.Pagos?.Sum(p => p.Monto) ?? 0m;

            var pagadas = deudas.Count(d =>
                SumPagos(d) >= (decimal)d.Monto - 0.01m
            );

            var aTiempo = deudas.Count(d =>
                SumPagos(d) >= (decimal)d.Monto - 0.01m &&
                (d.Pagos?.Max(p => (DateTime?)p.Fecha)
                    ?? DateTime.MinValue) <= d.FechaLimite
            );

            var montoActivo = deudas.Sum(d =>
                Math.Max(0m, (decimal)d.Monto - SumPagos(d))
            );

            var montoVencido = deudas
                .Where(d => d.FechaLimite < DateTime.Now)
                .Sum(d =>
                    Math.Max(0m, (decimal)d.Monto - SumPagos(d))
                );

            var pagos90d = deudas
                .SelectMany(d => d.Pagos ?? [])
                .Count(p => p.Fecha >= DateTime.Now.AddDays(-90));

            var ultAtraso = deudas
                .Where(d =>
                    d.FechaLimite < DateTime.Now &&
                    (decimal)d.Monto - SumPagos(d) > 0m
                )
                .Select(d => (DateTime?)d.FechaLimite)
                .DefaultIfEmpty(null)
                .Max();

            int diasDesdeAtraso = ultAtraso.HasValue
                ? (int)(DateTime.Now - ultAtraso.Value).TotalDays
                : 9999;

            double score = 100;

            score -= Math.Min((double)montoVencido, 100);
            score -= Math.Max(0, (totalDeudas - pagadas) * 2);

            score = Math.Max(0, Math.Min(100, score));

            string tier = score >= 85 ? "Excelente"
                         : score >= 70 ? "Bueno"
                         : score >= 50 ? "Regular"
                         : "Riesgoso";

            return Ok(new
            {
                clienteId,
                totalDeudas,
                deudasPagadas = pagadas,
                deudasPagadasATiempo = aTiempo,
                montoActivo,
                montoVencido,
                pagosUltimos90Dias = pagos90d,
                diasDesdeUltimoAtraso = diasDesdeAtraso,
                score,
                tier
            });
        }
    }
}
