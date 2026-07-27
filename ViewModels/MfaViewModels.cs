using System.ComponentModel.DataAnnotations;

namespace TechStoreMVC.ViewModels
{
    /// <summary>Pantalla de activación: QR + secreto + campo de confirmación.</summary>
    public class ActivarMfaViewModel
    {
        public string SecretoFormateado { get; set; } = string.Empty;
        public string UriOtpAuth { get; set; } = string.Empty;
        public string QrPngBase64 { get; set; } = string.Empty;

        [Required(ErrorMessage = "Ingresa el código de 6 dígitos de tu aplicación.")]
        [RegularExpression(@"^\d{6}$", ErrorMessage = "El código debe tener exactamente 6 dígitos.")]
        [Display(Name = "Código de verificación")]
        public string Codigo { get; set; } = string.Empty;
    }

    public class DesactivarMfaViewModel
    {
        [Required(ErrorMessage = "Ingresa un código válido para confirmar la desactivación.")]
        [RegularExpression(@"^\d{6}$", ErrorMessage = "El código debe tener exactamente 6 dígitos.")]
        [Display(Name = "Código de verificación")]
        public string Codigo { get; set; } = string.Empty;
    }

    /// <summary>Segundo paso del inicio de sesión.</summary>
    public class LoginMfaViewModel
    {
        [Required(ErrorMessage = "Ingresa el código de tu aplicación autenticadora.")]
        [Display(Name = "Código de verificación")]
        public string Codigo { get; set; } = string.Empty;

        [Display(Name = "Recordar este dispositivo por 30 días")]
        public bool RecordarDispositivo { get; set; }

        public bool RecordarSesion { get; set; }

        public string? ReturnUrl { get; set; }
    }

    /// <summary>Estado del segundo factor mostrado en el panel de seguridad.</summary>
    public class EstadoSeguridadViewModel
    {
        public bool MfaHabilitado { get; set; }
        public bool CorreoConfirmado { get; set; }
        public string Correo { get; set; } = string.Empty;
        public int CodigosRecuperacionRestantes { get; set; }
        public string DescripcionSmtp { get; set; } = string.Empty;
        public List<string>? CodigosRecuperacionNuevos { get; set; }
    }
}
