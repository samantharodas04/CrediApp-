using System.Security.Cryptography;
using CreditosApi.Data;
using CreditosApi.Models;
using Microsoft.EntityFrameworkCore;

namespace CreditosApi.Services
{
    public class OtpService
    {
        private const string TipoVerificacion = "Verificacion";
        private const string TipoRecuperacion = "Recuperacion";
        private readonly AppDbContext _context;
        private readonly EmailService _emailService;

        public OtpService(AppDbContext context, EmailService emailService)
        {
            _context = context;
            _emailService = emailService;
        }

        private async Task EnviarCodigoComunAsync(string email, int? clienteId, int? usuarioId, string tipo)
        {
            if (string.IsNullOrWhiteSpace(email))
                throw new InvalidOperationException("El correo electrónico es obligatorio.");
            if (clienteId.HasValue == usuarioId.HasValue)
                throw new InvalidOperationException("El código debe pertenecer a un cliente o a un tendero.");

            var anteriores = await _context.CodigosVerificacion
                .Where(c => !c.Utilizado && c.Tipo == tipo &&
                    (clienteId.HasValue ? c.ClienteId == clienteId : c.UsuarioId == usuarioId))
                .ToListAsync();
            foreach (var anterior in anteriores)
            {
                anterior.Utilizado = true;
                anterior.TokenActivacionHash = null;
                anterior.TokenRecuperacionHash = null;
            }

            var codigo = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");
            var ahora = DateTime.UtcNow;
            var registro = new CodigoVerificacion
            {
                ClienteId = clienteId,
                UsuarioId = usuarioId,
                Tipo = tipo,
                CodigoHash = BCrypt.Net.BCrypt.HashPassword(codigo),
                FechaCreacion = ahora,
                FechaExpiracion = ahora.AddMinutes(5),
                Intentos = 0,
                Verificado = false,
                Utilizado = false
            };
            _context.CodigosVerificacion.Add(registro);
            await _context.SaveChangesAsync();
            try
            {
                await _emailService.EnviarCodigoAsync(email.Trim(), codigo);
            }
            catch
            {
                registro.Utilizado = true;
                await _context.SaveChangesAsync();
                throw;
            }
        }

        // OTP de verificación de cuenta: métodos existentes.
        public async Task EnviarCodigoAsync(Cliente cliente)
        {
            if (cliente == null) throw new ArgumentNullException(nameof(cliente));
            await EnviarCodigoComunAsync(cliente.Email ?? string.Empty, cliente.Id, null, TipoVerificacion);
        }

        public async Task EnviarCodigoTenderoAsync(Usuario usuario)
        {
            if (usuario == null) throw new ArgumentNullException(nameof(usuario));
            await EnviarCodigoComunAsync(usuario.Email, null, usuario.Id, TipoVerificacion);
        }

        public async Task<string?> VerificarCodigoAsync(int clienteId, string codigo)
        {
            var registro = await ObtenerCodigoPendienteAsync(clienteId, null, TipoVerificacion);
            if (registro == null) return null;
            if (!VerificarCodigoInterno(registro, codigo))
            {
                await _context.SaveChangesAsync();
                return null;
            }
            var token = GenerarToken();
            registro.Verificado = true;
            registro.TokenActivacionHash = BCrypt.Net.BCrypt.HashPassword(token);
            registro.FechaTokenExpiracion = DateTime.UtcNow.AddMinutes(10);
            await _context.SaveChangesAsync();
            return token;
        }

        public async Task<CodigoVerificacion?> ObtenerAutorizacionActivacionAsync(int clienteId, string token)
        {
            var ahora = DateTime.UtcNow;
            var registros = await _context.CodigosVerificacion
                .Where(c => c.ClienteId == clienteId && c.Tipo == TipoVerificacion && c.Verificado && !c.Utilizado &&
                    c.TokenActivacionHash != null && c.FechaTokenExpiracion > ahora)
                .OrderByDescending(c => c.FechaCreacion).ToListAsync();
            return registros.FirstOrDefault(r => BCrypt.Net.BCrypt.Verify(token, r.TokenActivacionHash!));
        }

        public async Task<bool> VerificarCodigoTenderoAsync(int usuarioId, string codigo)
        {
            var registro = await ObtenerCodigoPendienteAsync(null, usuarioId, TipoVerificacion);
            if (registro == null) return false;
            if (!VerificarCodigoInterno(registro, codigo))
            {
                await _context.SaveChangesAsync();
                return false;
            }
            registro.Verificado = true;
            registro.Utilizado = true;
            await _context.SaveChangesAsync();
            return true;
        }

        // OTP de recuperación de contraseña.
        public Task EnviarCodigoRecuperacionClienteAsync(Cliente cliente)
        {
            if (cliente == null) throw new ArgumentNullException(nameof(cliente));
            var email = cliente.ClienteEmailLogin ?? cliente.Email ?? string.Empty;
            return EnviarCodigoComunAsync(email, cliente.Id, null, TipoRecuperacion);
        }

        public Task EnviarCodigoRecuperacionTenderoAsync(Usuario usuario)
        {
            if (usuario == null) throw new ArgumentNullException(nameof(usuario));
            return EnviarCodigoComunAsync(usuario.Email, null, usuario.Id, TipoRecuperacion);
        }

        public async Task<string?> VerificarCodigoRecuperacionAsync(int? clienteId, int? usuarioId, string codigo)
        {
            if (clienteId.HasValue == usuarioId.HasValue) return null;
            var registro = await ObtenerCodigoPendienteAsync(clienteId, usuarioId, TipoRecuperacion);
            if (registro == null) return null;
            if (!VerificarCodigoInterno(registro, codigo))
            {
                await _context.SaveChangesAsync();
                return null;
            }
            var token = GenerarToken();
            registro.Verificado = true;
            registro.TokenRecuperacionHash = BCrypt.Net.BCrypt.HashPassword(token);
            registro.FechaTokenRecuperacionExpiracion = DateTime.UtcNow.AddMinutes(10);
            await _context.SaveChangesAsync();
            return token;
        }

        public async Task<CodigoVerificacion?> ValidarTokenRecuperacionAsync(int? clienteId, int? usuarioId, string token)
        {
            if (clienteId.HasValue == usuarioId.HasValue || string.IsNullOrWhiteSpace(token)) return null;
            var ahora = DateTime.UtcNow;
            var query = _context.CodigosVerificacion.Where(c => c.Tipo == TipoRecuperacion && c.Verificado && !c.Utilizado &&
                c.TokenRecuperacionHash != null && c.FechaTokenRecuperacionExpiracion > ahora);
            query = clienteId.HasValue ? query.Where(c => c.ClienteId == clienteId.Value) : query.Where(c => c.UsuarioId == usuarioId!.Value);
            var registros = await query.OrderByDescending(c => c.FechaCreacion).ToListAsync();
            return registros.FirstOrDefault(r => BCrypt.Net.BCrypt.Verify(token, r.TokenRecuperacionHash!));
        }

        private async Task<CodigoVerificacion?> ObtenerCodigoPendienteAsync(int? clienteId, int? usuarioId, string tipo)
        {
            var ahora = DateTime.UtcNow;
            var consulta = _context.CodigosVerificacion.Where(c => !c.Utilizado && !c.Verificado &&
                c.FechaExpiracion > ahora && c.Tipo == tipo);
            if (clienteId.HasValue) consulta = consulta.Where(c => c.ClienteId == clienteId.Value);
            else if (usuarioId.HasValue) consulta = consulta.Where(c => c.UsuarioId == usuarioId.Value);
            else return null;
            return await consulta.OrderByDescending(c => c.FechaCreacion).FirstOrDefaultAsync();
        }

        private static string GenerarToken()
        {
            var bytes = RandomNumberGenerator.GetBytes(32);
            return Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        }

        private static bool VerificarCodigoInterno(CodigoVerificacion registro, string codigo)
        {
            if (string.IsNullOrWhiteSpace(codigo)) return false;
            if (registro.Intentos >= 5) { registro.Utilizado = true; return false; }
            registro.Intentos++;
            var correcto = BCrypt.Net.BCrypt.Verify(codigo, registro.CodigoHash);
            if (!correcto && registro.Intentos >= 5) registro.Utilizado = true;
            return correcto;
        }
    }
}
