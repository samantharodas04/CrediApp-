
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using CreditosApi.Data;
using CreditosApi.Services;

namespace CreditosApi.Controllers
{
    [ApiController]
    [Route("api/clientes-auth")]
    public class ClienteAuthController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly OtpService _otpService;

        public ClienteAuthController(
            AppDbContext context,
            OtpService otpService)
        {
            _context = context;
            _otpService = otpService;
        }

        // ======================= DTOs =======================

        public class SolicitarCodigoRequest
        {
            public string Dpi { get; set; } = string.Empty;
            public string Email { get; set; } = string.Empty;
        }

        public class VerificarCodigoRequest
        {
            public string Dpi { get; set; } = string.Empty;
            public string Email { get; set; } = string.Empty;
            public string Codigo { get; set; } = string.Empty;
        }

        public class ActivarCuentaClienteRequest
        {
            public string Dpi { get; set; } = string.Empty;
            public string Email { get; set; } = string.Empty;
            public string TokenActivacion { get; set; } = string.Empty;
            public string Password { get; set; } = string.Empty;
        }

        public class LoginClienteRequest
        {
            public string Email { get; set; } = string.Empty;
            public string Password { get; set; } = string.Empty;
        }

        public class RecuperarPasswordRequest { public string Email { get; set; } = string.Empty; }
        public class VerificarRecuperacionRequest { public string Email { get; set; } = string.Empty; public string Codigo { get; set; } = string.Empty; }
        public class RestablecerPasswordRequest { public string Email { get; set; } = string.Empty; public string Token { get; set; } = string.Empty; public string NuevaPassword { get; set; } = string.Empty; public string ConfirmarPassword { get; set; } = string.Empty; }

        // ======================= HELPERS =======================

        private static string HashPassword(string password)
        {
            return BCrypt.Net.BCrypt.HashPassword(password);
        }

        // Comprueba hashes SHA-256 antiguos.
        private static bool VerifyLegacyPassword(
            string password,
            string storedHash)
        {
            using var sha = SHA256.Create();

            var bytes = Encoding.UTF8.GetBytes(password);
            var hash = sha.ComputeHash(bytes);
            var legacyHash = Convert.ToBase64String(hash);

            return CryptographicOperations.FixedTimeEquals(
                Encoding.UTF8.GetBytes(legacyHash),
                Encoding.UTF8.GetBytes(storedHash));
        }

        // Comprueba BCrypt y SHA-256 antiguo.
        private static bool VerifyClientPassword(
            string password,
            string storedHash,
            out bool needsUpgrade)
        {
            needsUpgrade = false;

            if (string.IsNullOrWhiteSpace(storedHash))
                return false;

            if (storedHash.StartsWith("$2a$") ||
                storedHash.StartsWith("$2b$") ||
                storedHash.StartsWith("$2y$"))
            {
                return BCrypt.Net.BCrypt.Verify(
                    password,
                    storedHash);
            }

            var valid = VerifyLegacyPassword(
                password,
                storedHash);

            if (valid)
                needsUpgrade = true;

            return valid;
        }

        // Busca al cliente por DPI y correo registrado.
        private async Task<Models.Cliente?> BuscarClienteAsync(
            string dpi,
            string email)
        {
            var dpiNorm = dpi.Trim();
            var emailNorm = email.Trim().ToLowerInvariant();

            return await _context.Clientes.FirstOrDefaultAsync(c =>
                c.Dpi == dpiNorm &&
                c.Email != null &&
                c.Email.ToLower() == emailNorm);
        }

        // ======================= SOLICITAR OTP =======================

        [EnableRateLimiting("SolicitarCodigoOTP")]
        [HttpPost("solicitar-codigo")]
        public async Task<IActionResult> SolicitarCodigo(
            [FromBody] SolicitarCodigoRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.Dpi) ||
                string.IsNullOrWhiteSpace(request.Email))
            {
                return BadRequest(new
                {
                    ok = false,
                    message = "DPI y correo son requeridos."
                });
            }

            var cliente = await BuscarClienteAsync(
                request.Dpi,
                request.Email);

            // No revelar si el DPI o correo están registrados.
            if (cliente == null || cliente.ClienteCuentaActiva)
            {
                return Ok(new
                {
                    ok = true,
                    message = "Si los datos corresponden a una cuenta elegible, recibirás un código en el correo registrado."
                });
            }

            try
            {
                await _otpService.EnviarCodigoAsync(cliente);
            }
            catch (Exception ex)
{
            Console.WriteLine("ERROR AL ENVIAR OTP:");
            Console.WriteLine(ex.ToString());

            return StatusCode(500, new
            {
                ok = false,
                message = "No fue posible enviar el código. Revisa el registro del servidor."
            });
}

            return Ok(new
            {
                ok = true,
                message = "Si los datos corresponden a una cuenta elegible, recibirás un código en el correo registrado."
            });
        }

        // ======================= VERIFICAR OTP =======================

        [EnableRateLimiting("VerificarCodigoOTP")]
        [HttpPost("verificar-codigo")]
        public async Task<IActionResult> VerificarCodigo(
            [FromBody] VerificarCodigoRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.Dpi) ||
                string.IsNullOrWhiteSpace(request.Email) ||
                string.IsNullOrWhiteSpace(request.Codigo))
            {
                return BadRequest(new
                {
                    ok = false,
                    message = "DPI, correo y código son requeridos."
                });
            }

            if (request.Codigo.Length != 6 ||
                !request.Codigo.All(char.IsDigit))
            {
                return BadRequest(new
                {
                    ok = false,
                    message = "El código debe contener seis dígitos."
                });
            }

            var cliente = await BuscarClienteAsync(
                request.Dpi,
                request.Email);

            if (cliente == null || cliente.ClienteCuentaActiva)
            {
                return Unauthorized(new
                {
                    ok = false,
                    message = "No se pudo verificar el código."
                });
            }

            var token = await _otpService.VerificarCodigoAsync(
                cliente.Id,
                request.Codigo);

            if (token == null)
            {
                return Unauthorized(new
                {
                    ok = false,
                    message = "Código incorrecto, vencido o agotaste los intentos."
                });
            }

            return Ok(new
            {
                ok = true,
                message = "Correo verificado correctamente.",
                tokenActivacion = token
            });
        }

        // ======================= ACTIVAR CUENTA =======================

        
        [HttpPost("activar-cuenta")]
        public async Task<IActionResult> ActivarCuenta(
            [FromBody] ActivarCuentaClienteRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.Dpi) ||
                string.IsNullOrWhiteSpace(request.Email) ||
                string.IsNullOrWhiteSpace(request.TokenActivacion) ||
                string.IsNullOrWhiteSpace(request.Password))
            {
                return BadRequest(new
                {
                    ok = false,
                    message = "Todos los campos son requeridos."
                });
            }

            if (request.Password.Length < 8)
            {
                return BadRequest(new
                {
                    ok = false,
                    message = "La contraseña debe tener al menos 8 caracteres."
                });
            }

            var dpi = request.Dpi.Trim();
            var email = request.Email.Trim();

            // Buscar el registro donde se verificó el correo.
            var cliente = await BuscarClienteAsync(dpi, email);

            if (cliente == null)
            {
                return Unauthorized(new
                {
                    ok = false,
                    message = "No se pudo autorizar la activación."
                });
            }

            // Verificar el OTP asociado al registro original.
            var autorizacion =
                await _otpService.ObtenerAutorizacionActivacionAsync(
                    cliente.Id,
                    request.TokenActivacion);

            if (autorizacion == null || autorizacion.Utilizado)
            {
                return Unauthorized(new
                {
                    ok = false,
                    message = "La autorización es inválida o ha caducado."
                });
            }

            // Todos los registros con el mismo DPI representan
            // las relaciones de esa persona con sus tiendas.
            var clientesRelacionados = await _context.Clientes
                .Where(c => c.Dpi == dpi)
                .ToListAsync();

            if (!clientesRelacionados.Any())
            {
                return NotFound("No se encontraron registros del cliente.");
            }

            // Una única contraseña y correo de acceso para todos.
            var passwordHash = HashPassword(request.Password);
            var emailLogin = cliente.Email!.Trim();

            foreach (var relacionado in clientesRelacionados)
            {
                relacionado.ClienteEmailLogin = emailLogin;
                relacionado.ClientePasswordHash = passwordHash;
                relacionado.ClienteCuentaActiva = true;
            }

            autorizacion.Utilizado = true;
            autorizacion.TokenActivacionHash = null;
            autorizacion.FechaTokenExpiracion = null;

            await _context.SaveChangesAsync();

            return Ok(new
            {
                ok = true,
                message = "Cuenta activada correctamente para todas las tiendas.",
                clientesVinculados = clientesRelacionados.Count
            });
        }


        // ==========================================
        // RECUPERACIÓN DE CONTRASEÑA - CLIENTE
        // ==========================================

        private async Task<Models.Cliente?> BuscarClienteCuentaActivaAsync(string email)
        {
            var emailNorm = email.Trim().ToLowerInvariant();
            return await _context.Clientes
                .Where(c => c.ClienteCuentaActiva && c.ClienteEmailLogin != null && c.ClienteEmailLogin.ToLower() == emailNorm)
                .OrderBy(c => c.Id)
                .FirstOrDefaultAsync();
        }

        [EnableRateLimiting("SolicitarCodigoOTP")]
        [HttpPost("recuperar-password")]
        public async Task<IActionResult> RecuperarPassword([FromBody] RecuperarPasswordRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.Email)) return BadRequest(new { ok = false, message = "El correo es obligatorio." });
            var cliente = await BuscarClienteCuentaActivaAsync(request.Email);
            if (cliente != null)
            {
                try { await _otpService.EnviarCodigoRecuperacionClienteAsync(cliente); }
                catch (Exception ex) { Console.WriteLine("ERROR OTP RECUPERACIÓN CLIENTE: " + ex); }
            }
            return Ok(new { ok = true, message = "Si el correo corresponde a una cuenta activa, recibirás un código de recuperación." });
        }

        [EnableRateLimiting("VerificarCodigoOTP")]
        [HttpPost("verificar-recuperacion")]
        public async Task<IActionResult> VerificarRecuperacion([FromBody] VerificarRecuperacionRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrWhiteSpace(request.Codigo)) return BadRequest(new { ok = false, message = "Correo y código son obligatorios." });
            if (request.Codigo.Length != 6 || !request.Codigo.All(char.IsDigit)) return BadRequest(new { ok = false, message = "El código debe contener seis dígitos." });
            var cliente = await BuscarClienteCuentaActivaAsync(request.Email);
            if (cliente == null) return Unauthorized(new { ok = false, message = "No se pudo verificar el código." });
            var token = await _otpService.VerificarCodigoRecuperacionAsync(cliente.Id, null, request.Codigo);
            if (token == null) return Unauthorized(new { ok = false, message = "Código incorrecto, vencido o intentos agotados." });
            return Ok(new { ok = true, message = "Código verificado. Puedes establecer una nueva contraseña.", tokenRecuperacion = token });
        }

        [EnableRateLimiting("VerificarCodigoOTP")]
        [HttpPost("restablecer-password")]
        public async Task<IActionResult> RestablecerPassword([FromBody] RestablecerPasswordRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrWhiteSpace(request.Token) || string.IsNullOrWhiteSpace(request.NuevaPassword) || string.IsNullOrWhiteSpace(request.ConfirmarPassword)) return BadRequest(new { ok = false, message = "Todos los campos son obligatorios." });
            if (request.NuevaPassword.Length < 8) return BadRequest(new { ok = false, message = "La contraseña debe tener al menos 8 caracteres." });
            if (request.NuevaPassword != request.ConfirmarPassword) return BadRequest(new { ok = false, message = "Las contraseñas no coinciden." });
            var cliente = await BuscarClienteCuentaActivaAsync(request.Email);
            if (cliente == null) return Unauthorized(new { ok = false, message = "No se pudo autorizar el cambio de contraseña." });
            var autorizacion = await _otpService.ValidarTokenRecuperacionAsync(cliente.Id, null, request.Token);
            if (autorizacion == null) return Unauthorized(new { ok = false, message = "El token es inválido, ya fue utilizado o ha caducado." });
            var dpi = cliente.Dpi;
            var relacionados = await _context.Clientes.Where(c => c.Dpi == dpi && c.ClienteCuentaActiva).ToListAsync();
            if (relacionados.Count == 0) return NotFound(new { ok = false, message = "No se encontraron cuentas vinculadas." });
            var nuevoHash = BCrypt.Net.BCrypt.HashPassword(request.NuevaPassword);
            foreach (var relacionado in relacionados) relacionado.ClientePasswordHash = nuevoHash;
            autorizacion.Utilizado = true;
            autorizacion.TokenRecuperacionHash = null;
            autorizacion.FechaTokenRecuperacionExpiracion = null;
            await _context.SaveChangesAsync();
            return Ok(new { ok = true, message = "La contraseña se restableció correctamente para tu cuenta. Ya puedes iniciar sesión.", clientesVinculados = relacionados.Count });
        }

        // ======================= LOGIN DE CLIENTE =======================

        
        [EnableRateLimiting("LoginCliente")]
        [HttpPost("login-cliente")]
        public async Task<IActionResult> LoginCliente(
            [FromBody] LoginClienteRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.Email) ||
                string.IsNullOrWhiteSpace(request.Password))
            {
                return BadRequest(new
                {
                    ok = false,
                    message = "Email y contraseña son requeridos."
                });
            }

            var emailNorm = request.Email.Trim().ToLowerInvariant();

            // Buscar una cuenta activa con ese correo.
            var cliente = await _context.Clientes
                .Where(c =>
                    c.ClienteEmailLogin != null &&
                    c.ClienteEmailLogin.ToLower() == emailNorm &&
                    c.ClienteCuentaActiva)
                .OrderBy(c => c.Id)
                .FirstOrDefaultAsync();

            if (cliente == null ||
                string.IsNullOrWhiteSpace(cliente.ClientePasswordHash))
            {
                return Unauthorized(new
                {
                    ok = false,
                    message = "Credenciales inválidas o cuenta no activa."
                });
            }

            if (!VerifyClientPassword(
                request.Password,
                cliente.ClientePasswordHash,
                out bool needsUpgrade))
            {
                return Unauthorized(new
                {
                    ok = false,
                    message = "Correo o contraseña incorrectos."
                });
            }

            var clientesRelacionados = await _context.Clientes
                .Where(c => c.Dpi == cliente.Dpi)
                .Select(c => new
                {
                    c.Id,
                    c.UsuarioId,
                    c.Nombre
                })
                .ToListAsync();

            // Mantener compatibilidad con el código Flutter existente.
            if (needsUpgrade)
            {
                var nuevoHash = HashPassword(request.Password);

                var registros = await _context.Clientes
                    .Where(c => c.Dpi == cliente.Dpi)
                    .ToListAsync();

                foreach (var registro in registros)
                {
                    registro.ClientePasswordHash = nuevoHash;
                }

                await _context.SaveChangesAsync();
            }

            return Ok(new
            {
                ok = true,
                message = "Login de cliente exitoso.",
                clienteId = cliente.Id,
                clienteIds = clientesRelacionados.Select(c => c.Id).ToList(),
                nombre = cliente.Nombre,
                dpi = cliente.Dpi,
                email = cliente.ClienteEmailLogin,
                clientes = clientesRelacionados
            });
        }

    }
}
