using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;
using MimeKit.Text;
using TechStoreMVC.Models;

namespace TechStoreMVC.Services
{
    /// <summary>
    /// Envío de correo con MailKit sobre STARTTLS.
    ///
    /// CREDENCIALES: <c>Smtp:User</c> y <c>Smtp:Password</c> (contraseña de
    /// aplicación de Gmail o equivalente) se resuelven exclusivamente desde
    /// user-secrets, variables de entorno o secretos de Docker. Nunca aparecen
    /// en appsettings.json, en el código ni en la bitácora.
    ///
    /// MODO BUZÓN LOCAL: si no hay credenciales, en lugar de fallar se escribe el
    /// mensaje como archivo .eml en <c>Smtp:PickupDirectory</c>. Así el flujo
    /// completo —confirmación de correo, recuperación de contraseña— se puede
    /// demostrar y probar de punta a punta sin exponer una cuenta real, y basta
    /// con inyectar el secreto para que los mismos correos salgan de verdad.
    /// </summary>
    public class SmtpEmailSender : IEmailSender
    {
        private readonly SmtpOptions _options;
        private readonly IAuditService _auditoria;
        private readonly ILogger<SmtpEmailSender> _logger;
        private readonly IWebHostEnvironment _entorno;

        public SmtpEmailSender(
            IOptions<SmtpOptions> options,
            IAuditService auditoria,
            IWebHostEnvironment entorno,
            ILogger<SmtpEmailSender> logger)
        {
            _options = options.Value;
            _auditoria = auditoria;
            _entorno = entorno;
            _logger = logger;
        }

        public string DescribirConfiguracion()
        {
            if (!_options.Enabled) return "Correo deshabilitado por configuracion (Smtp:Enabled=false).";
            if (!_options.TieneCredenciales)
                return $"Modo buzon local: los correos se guardan como .eml en '{_options.PickupDirectory}'. " +
                       "Define Smtp:User y Smtp:Password (contrasena de aplicacion) para envio real.";
            return $"SMTP activo: {_options.Host}:{_options.Port} " +
                   $"({(_options.UseStartTls ? "STARTTLS" : "SSL directo")}) como {_options.User}.";
        }

        public async Task<ResultadoEnvioCorreo> EnviarAsync(
            string destinatario, string asunto, string cuerpoHtml, CancellationToken ct = default)
        {
            if (!_options.Enabled)
                return ResultadoEnvioCorreo.Falla("deshabilitado", "El envio de correo esta deshabilitado.");

            var mensaje = new MimeMessage();
            mensaje.From.Add(new MailboxAddress(_options.DisplayName, _options.From));
            mensaje.To.Add(MailboxAddress.Parse(destinatario));
            mensaje.Subject = asunto;
            mensaje.Body = new TextPart(TextFormat.Html) { Text = cuerpoHtml };

            ResultadoEnvioCorreo resultado;

            if (!_options.TieneCredenciales)
            {
                resultado = await GuardarEnBuzonLocalAsync(mensaje, ct);
            }
            else
            {
                resultado = await EnviarPorSmtpAsync(mensaje, ct);
            }

            // La bitácora guarda destinatario y asunto; jamás el cuerpo, que
            // contiene enlaces con tokens de un solo uso.
            await _auditoria.RegistrarAsync(
                AccionAuditoria.CorreoEnviado,
                resultado.Exito ? ResultadoAuditoria.Exito : ResultadoAuditoria.Fallo,
                "Correo", destinatario,
                $"Canal={resultado.Canal}; asunto='{asunto}'.");

            return resultado;
        }

        private async Task<ResultadoEnvioCorreo> EnviarPorSmtpAsync(MimeMessage mensaje, CancellationToken ct)
        {
            using var cliente = new SmtpClient();
            try
            {
                var seguridad = _options.UseStartTls
                    ? SecureSocketOptions.StartTls
                    : SecureSocketOptions.SslOnConnect;

                await cliente.ConnectAsync(_options.Host, _options.Port, seguridad, ct);
                await cliente.AuthenticateAsync(_options.User, _options.Password, ct);
                await cliente.SendAsync(mensaje, ct);
                await cliente.DisconnectAsync(true, ct);

                _logger.LogInformation("Correo enviado por SMTP a {Destinatario}", mensaje.To.ToString());
                return ResultadoEnvioCorreo.Ok("smtp", $"{_options.Host}:{_options.Port}");
            }
            catch (AuthenticationException)
            {
                // Nunca se registra la contraseña ni el usuario completo.
                _logger.LogError("SMTP: autenticacion rechazada por {Host}", _options.Host);
                return ResultadoEnvioCorreo.Falla("smtp",
                    "El servidor SMTP rechazo las credenciales. Verifica la contrasena de aplicacion.");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "SMTP: fallo el envio a traves de {Host}", _options.Host);
                return ResultadoEnvioCorreo.Falla("smtp", "No fue posible enviar el correo en este momento.");
            }
        }

        private async Task<ResultadoEnvioCorreo> GuardarEnBuzonLocalAsync(MimeMessage mensaje, CancellationToken ct)
        {
            try
            {
                var carpeta = Path.IsPathRooted(_options.PickupDirectory)
                    ? _options.PickupDirectory
                    : Path.Combine(_entorno.ContentRootPath, _options.PickupDirectory);

                Directory.CreateDirectory(carpeta);

                var nombre = $"{DateTime.UtcNow:yyyyMMdd-HHmmss-fff}-{Guid.NewGuid():N}.eml";
                var ruta = Path.Combine(carpeta, nombre);

                await using var archivo = File.Create(ruta);
                await mensaje.WriteToAsync(archivo, ct);

                _logger.LogWarning(
                    "SMTP sin credenciales: correo depositado en el buzon local {Ruta}", ruta);

                return ResultadoEnvioCorreo.Ok("buzon-local", ruta);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "No se pudo escribir el correo en el buzon local");
                return ResultadoEnvioCorreo.Falla("buzon-local", "No se pudo registrar el correo localmente.");
            }
        }
    }
}
