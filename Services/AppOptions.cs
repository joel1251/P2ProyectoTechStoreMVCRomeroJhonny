namespace TechStoreMVC.Services
{
    /// <summary>
    /// Configuración SMTP. <see cref="Password"/> jamás se escribe en
    /// appsettings.json: llega por user-secrets, variable de entorno
    /// <c>Smtp__Password</c> o secreto de Docker <c>/run/secrets/Smtp__Password</c>.
    /// </summary>
    public class SmtpOptions
    {
        public const string Section = "Smtp";

        public string Host { get; set; } = "smtp.gmail.com";
        public int Port { get; set; } = 587;
        public bool UseStartTls { get; set; } = true;
        public string From { get; set; } = "no-reply@techstore.local";
        public string DisplayName { get; set; } = "TechStore";
        public bool Enabled { get; set; } = true;

        /// <summary>Usuario SMTP (normalmente el correo emisor).</summary>
        public string? User { get; set; }

        /// <summary>Contraseña de aplicación. Solo desde secretos externos.</summary>
        public string? Password { get; set; }

        /// <summary>
        /// Carpeta donde se depositan los .eml cuando no hay credenciales.
        /// Permite demostrar todo el flujo de correo sin exponer una cuenta real.
        /// </summary>
        public string PickupDirectory { get; set; } = "App_Data/Smtp";

        public bool TieneCredenciales =>
            !string.IsNullOrWhiteSpace(User) && !string.IsNullOrWhiteSpace(Password);
    }

    public class PayPalOptions
    {
        public const string Section = "Payments:PayPal";

        public string Mode { get; set; } = "sandbox";
        public string BaseUrl { get; set; } = "https://api-m.sandbox.paypal.com";
        public string Currency { get; set; } = "USD";
        public bool Enabled { get; set; } = true;

        public string? ClientId { get; set; }
        public string? ClientSecret { get; set; }

        public bool EstaConfigurado =>
            !string.IsNullOrWhiteSpace(ClientId) && !string.IsNullOrWhiteSpace(ClientSecret);
    }

    public class PayPhoneOptions
    {
        public const string Section = "Payments:PayPhone";

        public string Mode { get; set; } = "sandbox";
        public string BaseUrl { get; set; } = "https://pay.payphonetodoesposible.com";
        public string Currency { get; set; } = "USD";
        public int CurrencyCode { get; set; } = 840;
        public bool Enabled { get; set; } = true;

        /// <summary>Bearer token de la aplicación PayPhone.</summary>
        public string? Token { get; set; }

        /// <summary>Identificador de la tienda (StoreId).</summary>
        public string? StoreId { get; set; }

        public bool EstaConfigurado =>
            !string.IsNullOrWhiteSpace(Token) && !string.IsNullOrWhiteSpace(StoreId);
    }

    public class PaymentsOptions
    {
        public const string Section = "Payments";

        /// <summary>Minutos que una venta pendiente conserva el stock reservado.</summary>
        public int ReservaMinutos { get; set; } = 20;

        /// <summary>Tope de intentos de pago por venta (freno anti-abuso).</summary>
        public int MaxIntentosPorVenta { get; set; } = 5;
    }

    public class OllamaOptions
    {
        public const string Section = "Ollama";

        public string BaseUrl { get; set; } = "http://localhost:11434";
        public string Model { get; set; } = "llama3.2";
        public int TimeoutSeconds { get; set; } = 30;
        public bool Enabled { get; set; } = true;
    }

    public class AuditOptions
    {
        public const string Section = "Audit";

        public bool Enabled { get; set; } = true;
        public int RetencionDias { get; set; } = 365;
    }
}
