using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using CreditosApi.Data;
using CreditosApi.Models;
using CreditosApi.Services;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;

namespace CreditosApi.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class AuthController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly IConfiguration _configuration;
        private readonly OtpService _otpService;

        public AuthController(
            AppDbContext context,
            IConfiguration configuration,
            OtpService otpService)
        {
            _context = context;
            _configuration = configuration;
            _otpService = otpService;
        }

        // ==========================================
        // DTOs
        // ==========================================

        public class RegistroTenderoRequest
        {
            public string Nombre { get; set; } = string.Empty;
            public string Apellido { get; set; } = string.Empty;
            public string NombreTienda { get; set; } = string.Empty;
            public string Email { get; set; } = string.Empty;
            public string Dpi { get; set; } = string.Empty;
            public string Password { get; set; } = string.Empty;
        }

        public class VerificarTenderoRequest
        {
            public string Email { get; set; } = string.Empty;
            public string Codigo { get; set; } = string.Empty;
        }

        public class ReenviarCodigoRequest
        {
            public string Email { get; set; } = string.Empty;
        }

        public class LoginRequest
        {
            public string Email { get; set; } = string.Empty;
            public string Password { get; set; } = string.Empty;
        }

        public class RecuperarPasswordRequest { public string Email { get; set; } = string.Empty; }
        public class VerificarRecuperacionRequest { public string Email { get; set; } = string.Empty; public string Codigo { get; set; } = string.Empty; }
        public class RestablecerPasswordRequest { public string Email { get; set; } = string.Empty; public string Token { get; set; } = string.Empty; public string NuevaPassword { get; set; } = string.Empty; public string ConfirmarPassword { get; set; } = string.Empty; }

        // ==========================================
        // REGISTRO DE TENDERO
        // ==========================================

        [EnableRateLimiting("SolicitarCodigoOTP")]
        [HttpPost("register")]
        public async Task<IActionResult> Register(
            [FromBody] RegistroTenderoRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.Nombre) ||
                string.IsNullOrWhiteSpace(request.Apellido) ||
                string.IsNullOrWhiteSpace(request.NombreTienda) ||
                string.IsNullOrWhiteSpace(request.Email) ||
                string.IsNullOrWhiteSpace(request.Dpi) ||
                string.IsNullOrWhiteSpace(request.Password))
            {
                return BadRequest(new
                {
                    ok = false,
                    message = "Todos los campos son obligatorios."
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

            var email = request.Email.Trim().ToLowerInvariant();
            var dpi = request.Dpi.Trim();
            var nombreTienda = request.NombreTienda.Trim();

            if (nombreTienda.Length > 150)
            {
                return BadRequest(new
                {
                    ok = false,
                    message = "El nombre de la tienda no puede superar 150 caracteres."
                });
            }

            if (await _context.Usuarios.AnyAsync(
                u => u.Email.ToLower() == email))
            {
                return Conflict(new
                {
                    ok = false,
                    message = "El correo ya está registrado."
                });
            }

            if (await _context.Usuarios.AnyAsync(
                u => u.Dpi == dpi))
            {
                return Conflict(new
                {
                    ok = false,
                    message = "El DPI ya está registrado."
                });
            }

            var usuario = new Usuario
            {
                Nombre = request.Nombre.Trim(),
                Apellido = request.Apellido.Trim(),
                NombreTienda = nombreTienda,
                Email = email,
                Dpi = dpi,
                Password = BCrypt.Net.BCrypt.HashPassword(
                    request.Password),
                FechaRegistro = DateTime.Now,
                EmailVerificado = false
            };

            _context.Usuarios.Add(usuario);

            await _context.SaveChangesAsync();

            try
            {
                await _otpService.EnviarCodigoTenderoAsync(usuario);
            }
            catch (Exception ex)
            {
                Console.WriteLine(
                    "ERROR AL ENVIAR OTP AL TENDERO:");

                Console.WriteLine(ex.ToString());

                return StatusCode(500, new
                {
                    ok = false,
                    message = "La cuenta fue registrada, pero no se pudo enviar el código. Puedes solicitar otro."
                });
            }

            return Ok(new
            {
                ok = true,
                message = "Registro correcto. Revisa tu correo para obtener el código de verificación.",
                usuarioId = usuario.Id,
                email = usuario.Email,
                requiereVerificacion = true
            });
        }

        // ==========================================
        // REENVIAR CÓDIGO OTP
        // ==========================================

        [EnableRateLimiting("SolicitarCodigoOTP")]
        [HttpPost("reenviar-codigo")]
        public async Task<IActionResult> ReenviarCodigo(
            [FromBody] ReenviarCodigoRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.Email))
            {
                return BadRequest(new
                {
                    ok = false,
                    message = "El correo es obligatorio."
                });
            }

            var email = request.Email.Trim().ToLowerInvariant();

            var usuario = await _context.Usuarios
                .FirstOrDefaultAsync(
                    u => u.Email.ToLower() == email);

            if (usuario == null || usuario.EmailVerificado)
            {
                return Ok(new
                {
                    ok = true,
                    message = "Si existe una cuenta pendiente de verificación, recibirás un código."
                });
            }

            try
            {
                await _otpService.EnviarCodigoTenderoAsync(usuario);
            }
            catch (Exception ex)
            {
                Console.WriteLine(
                    "ERROR AL REENVIAR OTP:");

                Console.WriteLine(ex.ToString());

                return StatusCode(500, new
                {
                    ok = false,
                    message = "No fue posible enviar el código."
                });
            }

            return Ok(new
            {
                ok = true,
                message = "Si existe una cuenta pendiente de verificación, recibirás un código."
            });
        }

        // ==========================================
        // VERIFICAR CÓDIGO OTP
        // ==========================================

        [EnableRateLimiting("VerificarCodigoOTP")]
        [HttpPost("verificar-codigo")]
        public async Task<IActionResult> VerificarCodigo(
            [FromBody] VerificarTenderoRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.Email) ||
                string.IsNullOrWhiteSpace(request.Codigo))
            {
                return BadRequest(new
                {
                    ok = false,
                    message = "Correo y código son obligatorios."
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

            var email = request.Email.Trim().ToLowerInvariant();

            var usuario = await _context.Usuarios
                .FirstOrDefaultAsync(
                    u => u.Email.ToLower() == email);

            if (usuario == null)
            {
                return Unauthorized(new
                {
                    ok = false,
                    message = "No se pudo verificar el código."
                });
            }

            if (usuario.EmailVerificado)
            {
                return Ok(new
                {
                    ok = true,
                    message = "El correo ya está verificado."
                });
            }

            var correcto =
                await _otpService.VerificarCodigoTenderoAsync(
                    usuario.Id,
                    request.Codigo);

            if (!correcto)
            {
                return Unauthorized(new
                {
                    ok = false,
                    message = "Código incorrecto, vencido o agotaste los intentos."
                });
            }

            usuario.EmailVerificado = true;

            await _context.SaveChangesAsync();

            return Ok(new
            {
                ok = true,
                message = "Correo verificado correctamente. Ya puedes iniciar sesión.",
                usuarioId = usuario.Id,
                email = usuario.Email
            });
        }

        // ==========================================
        // LOGIN DE PROPIETARIO / TENDERO
        // ==========================================

        [EnableRateLimiting("LoginPropietario")]
        [HttpPost("login")]
        public async Task<IActionResult> Login(
            [FromBody] LoginRequest login)
        {
            if (string.IsNullOrWhiteSpace(login.Email) ||
                string.IsNullOrWhiteSpace(login.Password))
            {
                return BadRequest(new
                {
                    ok = false,
                    message = "Correo y contraseña son obligatorios."
                });
            }

            var email = login.Email.Trim().ToLowerInvariant();

            var user = await _context.Usuarios
                .FirstOrDefaultAsync(
                    u => u.Email.ToLower() == email);

            if (user == null ||
                !BCrypt.Net.BCrypt.Verify(
                    login.Password,
                    user.Password))
            {
                return Unauthorized(new
                {
                    ok = false,
                    message = "Correo o contraseña incorrectos."
                });
            }

            if (!user.EmailVerificado)
            {
                return Unauthorized(new
                {
                    ok = false,
                    requiereVerificacion = true,
                    message = "Debes verificar tu correo antes de iniciar sesión."
                });
            }

            var claims = new[]
            {
                new Claim(
                    ClaimTypes.NameIdentifier,
                    user.Id.ToString()),

                new Claim(
                    ClaimTypes.Name,
                    user.Nombre),

                new Claim(
                    ClaimTypes.Email,
                    user.Email),

                new Claim(
                    ClaimTypes.Role,
                    "Propietario")
            };

            var jwtKey = _configuration["Jwt:Key"];
            var jwtIssuer = _configuration["Jwt:Issuer"];
            var jwtAudience = _configuration["Jwt:Audience"];

            if (string.IsNullOrWhiteSpace(jwtKey) ||
                string.IsNullOrWhiteSpace(jwtIssuer) ||
                string.IsNullOrWhiteSpace(jwtAudience))
            {
                return StatusCode(
                    500,
                    "La configuración JWT está incompleta.");
            }

            var key = new SymmetricSecurityKey(
                Encoding.UTF8.GetBytes(jwtKey));

            var credentials = new SigningCredentials(
                key,
                SecurityAlgorithms.HmacSha256);

            var expiration = DateTime.UtcNow.AddHours(2);

            var token = new JwtSecurityToken(
                issuer: jwtIssuer,
                audience: jwtAudience,
                claims: claims,
                expires: expiration,
                signingCredentials: credentials);

            var tokenString = new JwtSecurityTokenHandler()
                .WriteToken(token);

            return Ok(new
            {
                message = "Login exitoso.",
                token = tokenString,
                expiration = expiration,

                usuario = new
                {
                    user.Id,
                    user.Nombre,
                    user.Apellido,
                    user.NombreTienda,
                    user.Email,
                    user.Dpi,
                    user.FechaRegistro,
                    user.EmailVerificado
                }
            });
        }

        // ==========================================
        // RECUPERACIÓN DE CONTRASEÑA - TENDERO
        // ==========================================

        [EnableRateLimiting("SolicitarCodigoOTP")]
        [HttpPost("recuperar-password")]
        public async Task<IActionResult> RecuperarPassword([FromBody] RecuperarPasswordRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.Email)) return BadRequest(new { ok = false, message = "El correo es obligatorio." });
            var email = request.Email.Trim().ToLowerInvariant();
            var usuario = await _context.Usuarios.FirstOrDefaultAsync(u => u.Email.ToLower() == email && u.EmailVerificado);
            if (usuario != null)
            {
                try { await _otpService.EnviarCodigoRecuperacionTenderoAsync(usuario); }
                catch (Exception ex) { Console.WriteLine("ERROR OTP RECUPERACIÓN TENDERO: " + ex); }
            }
            return Ok(new { ok = true, message = "Si el correo corresponde a una cuenta activa, recibirás un código de recuperación." });
        }

        [EnableRateLimiting("VerificarCodigoOTP")]
        [HttpPost("verificar-recuperacion")]
        public async Task<IActionResult> VerificarRecuperacion([FromBody] VerificarRecuperacionRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrWhiteSpace(request.Codigo)) return BadRequest(new { ok = false, message = "Correo y código son obligatorios." });
            if (request.Codigo.Length != 6 || !request.Codigo.All(char.IsDigit)) return BadRequest(new { ok = false, message = "El código debe contener seis dígitos." });
            var email = request.Email.Trim().ToLowerInvariant();
            var usuario = await _context.Usuarios.FirstOrDefaultAsync(u => u.Email.ToLower() == email && u.EmailVerificado);
            if (usuario == null) return Unauthorized(new { ok = false, message = "No se pudo verificar el código." });
            var token = await _otpService.VerificarCodigoRecuperacionAsync(null, usuario.Id, request.Codigo);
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
            var email = request.Email.Trim().ToLowerInvariant();
            var usuario = await _context.Usuarios.FirstOrDefaultAsync(u => u.Email.ToLower() == email && u.EmailVerificado);
            if (usuario == null) return Unauthorized(new { ok = false, message = "No se pudo autorizar el cambio de contraseña." });
            var autorizacion = await _otpService.ValidarTokenRecuperacionAsync(null, usuario.Id, request.Token);
            if (autorizacion == null) return Unauthorized(new { ok = false, message = "El token es inválido, ya fue utilizado o ha caducado." });
            usuario.Password = BCrypt.Net.BCrypt.HashPassword(request.NuevaPassword);
            autorizacion.Utilizado = true;
            autorizacion.TokenRecuperacionHash = null;
            autorizacion.FechaTokenRecuperacionExpiracion = null;
            await _context.SaveChangesAsync();
            return Ok(new { ok = true, message = "La contraseña se restableció correctamente. Ya puedes iniciar sesión." });
        }

        // ==========================================
        // OBTENER USUARIO AUTENTICADO
        // ==========================================

        [Authorize]
        [HttpGet("me")]
        public IActionResult GetCurrentUser()
        {
            var id = User.FindFirst(
                ClaimTypes.NameIdentifier)?.Value;

            var email = User.FindFirst(
                ClaimTypes.Email)?.Value;

            var role = User.FindFirst(
                ClaimTypes.Role)?.Value;

            if (string.IsNullOrEmpty(id))
            {
                return Unauthorized(
                    "No se pudo identificar al usuario.");
            }

            return Ok(new
            {
                mensaje = "Token válido.",
                usuarioId = id,
                email = email,
                rol = role
            });
        }
    }
}