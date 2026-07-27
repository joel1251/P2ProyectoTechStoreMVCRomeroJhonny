using System.ComponentModel.DataAnnotations;

namespace TechStoreMVC.Models
{
    /// <summary>
    /// Bitácora inmutable de acciones importantes.
    ///
    /// A diferencia del resto del dominio NO implementa <see cref="ISoftDeletable"/>
    /// ni <see cref="IAuditable"/>: una bitácora que se puede desactivar o
    /// reescribir no sirve como evidencia. Tampoco lleva filtro global de
    /// consulta, para que el administrador vea absolutamente todo.
    ///
    /// Regla de oro: aquí jamás entran contraseñas, tokens, secretos TOTP,
    /// claves de API ni números de tarjeta. El saneamiento lo garantiza
    /// <c>AuditService</c>.
    /// </summary>
    public class AuditLog
    {
        public long Id { get; set; }

        public DateTime Fecha { get; set; } = DateTime.UtcNow;

        /// <summary>Id de Identity, o null si la acción fue anónima.</summary>
        [StringLength(450)]
        public string? UsuarioId { get; set; }

        /// <summary>Correo o nombre mostrado; "anonimo" cuando no hay sesión.</summary>
        [StringLength(256)]
        public string Usuario { get; set; } = "anonimo";

        /// <summary>Acción de negocio: Login, CheckoutIniciado, PagoAprobado...</summary>
        [Required]
        [StringLength(80)]
        public string Accion { get; set; } = string.Empty;

        /// <summary>Entidad afectada: Venta, Producto, ApplicationUser...</summary>
        [StringLength(80)]
        public string? Entidad { get; set; }

        /// <summary>Clave primaria de la entidad afectada, en texto.</summary>
        [StringLength(80)]
        public string? EntidadId { get; set; }

        /// <summary>Exito | Fallo | Denegado</summary>
        [Required]
        [StringLength(20)]
        public string Resultado { get; set; } = ResultadoAuditoria.Exito;

        /// <summary>IP de origen resuelta tras X-Forwarded-For.</summary>
        [StringLength(64)]
        public string? IpOrigen { get; set; }

        [StringLength(256)]
        public string? UserAgent { get; set; }

        /// <summary>Detalle saneado y truncado. Nunca contiene secretos.</summary>
        [StringLength(1000)]
        public string? Detalle { get; set; }
    }

    public static class ResultadoAuditoria
    {
        public const string Exito = "Exito";
        public const string Fallo = "Fallo";
        public const string Denegado = "Denegado";
    }

    /// <summary>Nombres canónicos de acciones auditadas.</summary>
    public static class AccionAuditoria
    {
        public const string Login = "Login";
        public const string LoginMfa = "LoginMfa";
        public const string Logout = "Logout";
        public const string Registro = "Registro";
        public const string ConfirmacionCorreo = "ConfirmacionCorreo";
        public const string RecuperacionPassword = "RecuperacionPassword";
        public const string CambioPassword = "CambioPassword";
        public const string MfaActivado = "MfaActivado";
        public const string MfaDesactivado = "MfaDesactivado";
        public const string CheckoutIniciado = "CheckoutIniciado";
        public const string VentaCreada = "VentaCreada";
        public const string PagoIniciado = "PagoIniciado";
        public const string PagoAprobado = "PagoAprobado";
        public const string PagoRechazado = "PagoRechazado";
        public const string PagoCancelado = "PagoCancelado";
        public const string VentaExpirada = "VentaExpirada";
        public const string StockInsuficiente = "StockInsuficiente";
        public const string AccesoDenegado = "AccesoDenegado";
        public const string CorreoEnviado = "CorreoEnviado";
        public const string ConsultaIa = "ConsultaIa";
        public const string EntidadCreada = "EntidadCreada";
        public const string EntidadActualizada = "EntidadActualizada";
        public const string EntidadEliminada = "EntidadEliminada";
    }
}
