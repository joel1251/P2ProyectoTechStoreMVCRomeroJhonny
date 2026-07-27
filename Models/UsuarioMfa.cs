using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace TechStoreMVC.Models
{
    /// <summary>
    /// Segundo factor TOTP (RFC 6238) de un usuario.
    ///
    /// El secreto NUNCA se guarda en claro: <see cref="SecretoProtegido"/> es el
    /// resultado de <c>IDataProtector.Protect()</c> con el propósito
    /// "TechStore.Mfa.Totp.v1", cuyas llaves viven fuera de la base de datos
    /// (volumen/secreto de Docker). Un volcado de la base es por lo tanto
    /// insuficiente para clonar el segundo factor.
    ///
    /// Los códigos de recuperación se guardan únicamente como hash SHA-256.
    /// </summary>
    public class UsuarioMfa
    {
        public int Id { get; set; }

        [Required]
        [StringLength(450)]
        public string UsuarioId { get; set; } = string.Empty;

        [ForeignKey("UsuarioId")]
        public ApplicationUser? Usuario { get; set; }

        /// <summary>Secreto TOTP cifrado con Data Protection (jamás en claro).</summary>
        [Required]
        public string SecretoProtegido { get; set; } = string.Empty;

        /// <summary>False mientras el usuario no confirme un código válido.</summary>
        public bool Habilitado { get; set; }

        public DateTime FechaCreacion { get; set; } = DateTime.UtcNow;

        public DateTime? FechaActivacion { get; set; }

        public DateTime? FechaDesactivacion { get; set; }

        /// <summary>
        /// Último paso de tiempo TOTP consumido. Bloquea la reutilización de un
        /// código dentro de su propia ventana de validez (anti-replay).
        /// </summary>
        public long UltimoPasoUsado { get; set; }

        /// <summary>
        /// Desfase de reloj observado en el último inicio de sesión, en pasos de
        /// 30 s. Sirve para diagnosticar relojes desincronizados en la defensa.
        /// </summary>
        public int UltimoDesfasePasos { get; set; }

        /// <summary>Hashes SHA-256 de los códigos de recuperación, separados por ';'.</summary>
        [StringLength(2000)]
        public string? CodigosRecuperacionHash { get; set; }

        public int CodigosRecuperacionRestantes { get; set; }
    }
}
