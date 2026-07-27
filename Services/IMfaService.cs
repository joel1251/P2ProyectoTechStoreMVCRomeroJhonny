namespace TechStoreMVC.Services
{
    public record InscripcionMfa(string SecretoBase32, string UriOtpAuth, string QrPngBase64);

    public record ResultadoValidacionMfa(
        bool Valido,
        string? Error,
        int DesfasePasos = 0,
        bool UsoCodigoRecuperacion = false)
    {
        public static ResultadoValidacionMfa Ok(int desfase, bool recuperacion = false)
            => new(true, null, desfase, recuperacion);

        public static ResultadoValidacionMfa Falla(string error) => new(false, error);
    }

    public interface IMfaService
    {
        Task<bool> EstaHabilitadoAsync(string usuarioId, CancellationToken ct = default);

        /// <summary>
        /// Emite (o reemplaza) un secreto pendiente de confirmación y devuelve el
        /// QR listo para mostrar. El secreto se guarda cifrado de inmediato.
        /// </summary>
        Task<InscripcionMfa> IniciarInscripcionAsync(
            string usuarioId, string cuenta, CancellationToken ct = default);

        /// <summary>Confirma la inscripción validando un primer código.</summary>
        Task<ResultadoValidacionMfa> ConfirmarInscripcionAsync(
            string usuarioId, string codigo, CancellationToken ct = default);

        /// <summary>Valida un código en el inicio de sesión (o un código de recuperación).</summary>
        Task<ResultadoValidacionMfa> ValidarCodigoAsync(
            string usuarioId, string codigo, CancellationToken ct = default);

        /// <summary>Desactiva el segundo factor exigiendo un código válido vigente.</summary>
        Task<ResultadoValidacionMfa> DesactivarAsync(
            string usuarioId, string codigo, CancellationToken ct = default);

        /// <summary>Genera un juego nuevo de códigos de recuperación (en claro, una sola vez).</summary>
        Task<List<string>> RegenerarCodigosRecuperacionAsync(
            string usuarioId, CancellationToken ct = default);

        Task<int> CodigosRecuperacionRestantesAsync(string usuarioId, CancellationToken ct = default);
    }
}
