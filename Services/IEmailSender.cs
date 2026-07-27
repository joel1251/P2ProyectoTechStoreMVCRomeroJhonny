namespace TechStoreMVC.Services
{
    public record ResultadoEnvioCorreo(bool Exito, string Canal, string? Detalle, string? Error)
    {
        public static ResultadoEnvioCorreo Ok(string canal, string? detalle = null) => new(true, canal, detalle, null);
        public static ResultadoEnvioCorreo Falla(string canal, string error) => new(false, canal, null, error);
    }

    public interface IEmailSender
    {
        /// <summary>
        /// Envía un correo HTML. Nunca lanza: devuelve el resultado para que el
        /// llamador decida, porque un SMTP caído no debe impedir que un usuario
        /// termine de registrarse.
        /// </summary>
        Task<ResultadoEnvioCorreo> EnviarAsync(
            string destinatario, string asunto, string cuerpoHtml, CancellationToken ct = default);

        /// <summary>Diagnóstico para el panel de administración.</summary>
        string DescribirConfiguracion();
    }
}
