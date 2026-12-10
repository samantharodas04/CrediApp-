using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace CreditosApi.Models
{
    public class CodigoVerificacion
    {
        [Key]
        public int Id { get; set; }

        public int? ClienteId { get; set; }
        public int? UsuarioId { get; set; }

        [Required]
        [MaxLength(200)]
        public string CodigoHash { get; set; } = string.Empty;

        // Distingue verificación de correo y recuperación de contraseña.
        [Required]
        [MaxLength(30)]
        public string Tipo { get; set; } = "Verificacion";

        [MaxLength(200)]
        public string? TokenActivacionHash { get; set; }
        public DateTime? FechaTokenExpiracion { get; set; }

        [MaxLength(200)]
        public string? TokenRecuperacionHash { get; set; }
        public DateTime? FechaTokenRecuperacionExpiracion { get; set; }

        [Required]
        public DateTime FechaExpiracion { get; set; }
        public int Intentos { get; set; } = 0;
        public bool Verificado { get; set; } = false;
        public bool Utilizado { get; set; } = false;
        public DateTime FechaCreacion { get; set; } = DateTime.UtcNow;

        [ForeignKey(nameof(ClienteId))]
        public Cliente? Cliente { get; set; }

        [ForeignKey(nameof(UsuarioId))]
        public Usuario? Usuario { get; set; }
    }
}
