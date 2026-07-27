using System.Security.Claims;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;
using TechStoreMVC.Data;
using TechStoreMVC.Models;

namespace TechStoreMVC.Services
{
    /// <summary>
    /// Escribe la bitácora de acciones importantes.
    ///
    /// Escribe en su PROPIO <see cref="AppDbContext"/> (creado desde
    /// <see cref="IServiceScopeFactory"/>) para que un rollback de la
    /// transacción de negocio no borre la evidencia del intento fallido: si un
    /// pago se cae, el registro "PagoRechazado" debe sobrevivir.
    /// </summary>
    public class AuditService : IAuditService
    {
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly IHttpContextAccessor _http;
        private readonly ILogger<AuditService> _logger;
        private readonly AuditOptions _options;

        public AuditService(
            IServiceScopeFactory scopeFactory,
            IHttpContextAccessor http,
            IOptions<AuditOptions> options,
            ILogger<AuditService> logger)
        {
            _scopeFactory = scopeFactory;
            _http = http;
            _options = options.Value;
            _logger = logger;
        }

        /// <summary>
        /// Claves cuyo VALOR nunca puede aparecer en la bitácora. Se aplica sobre
        /// el texto libre de <c>detalle</c> antes de persistirlo.
        /// </summary>
        private static readonly Regex PatronSecretos = new(
            @"(?i)\b(password|passwd|contrase(?:n|ñ)a|clave|secret|secreto|token|bearer|apikey|api[_-]?key|client[_-]?secret|authorization|otp|totp|codigo[_-]?recuperacion|card|tarjeta|cvv|cvc|pan)\b\s*[:=]\s*[^\s,;}\]]+",
            RegexOptions.Compiled);

        /// <summary>Secuencias que parecen tarjetas o secretos largos en base64/hex.</summary>
        private static readonly Regex PatronTarjeta = new(
            @"\b(?:\d[ -]?){13,19}\b", RegexOptions.Compiled);

        private static readonly Regex PatronTokenLargo = new(
            @"\b[A-Za-z0-9_\-]{40,}\b", RegexOptions.Compiled);

        public async Task RegistrarAsync(
            string accion,
            string resultado = ResultadoAuditoria.Exito,
            string? entidad = null,
            string? entidadId = null,
            string? detalle = null,
            string? usuarioIdExplicito = null,
            string? usuarioNombreExplicito = null)
        {
            if (!_options.Enabled) return;

            try
            {
                var ctx = _http.HttpContext;
                var principal = ctx?.User;

                var registro = new AuditLog
                {
                    Fecha = DateTime.UtcNow,
                    Accion = Truncar(accion, 80),
                    Resultado = Truncar(resultado, 20),
                    Entidad = Truncar(entidad, 80),
                    EntidadId = Truncar(entidadId, 80),
                    UsuarioId = usuarioIdExplicito
                                ?? principal?.FindFirstValue(ClaimTypes.NameIdentifier),
                    Usuario = Truncar(
                        usuarioNombreExplicito
                        ?? (principal?.Identity?.IsAuthenticated == true ? principal.Identity.Name : null)
                        ?? "anonimo", 256)!,
                    IpOrigen = Truncar(ResolverIp(ctx), 64),
                    UserAgent = Truncar(ctx?.Request?.Headers.UserAgent.ToString(), 256),
                    Detalle = Truncar(Sanear(detalle), 1000)
                };

                // Scope propio: la bitácora no participa de la transacción de negocio.
                using var scope = _scopeFactory.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                db.AuditLogs.Add(registro);
                await db.SaveChangesAsync();
            }
            catch (Exception ex)
            {
                // Una bitácora caída nunca debe romper el flujo del usuario.
                _logger.LogError(ex, "No se pudo escribir la auditoria para la accion {Accion}", accion);
            }
        }

        /// <summary>
        /// Resuelve la IP real respetando X-Forwarded-For (la app corre detrás de
        /// proxy en Docker Swarm). <c>UseForwardedHeaders</c> ya normaliza
        /// RemoteIpAddress; el header se consulta como respaldo.
        /// </summary>
        private static string? ResolverIp(HttpContext? ctx)
        {
            if (ctx == null) return null;

            var remota = ctx.Connection.RemoteIpAddress?.ToString();
            if (!string.IsNullOrWhiteSpace(remota) && remota != "::1")
                return remota;

            var forwarded = ctx.Request.Headers["X-Forwarded-For"].ToString();
            if (!string.IsNullOrWhiteSpace(forwarded))
                return forwarded.Split(',')[0].Trim();

            return remota ?? "desconocida";
        }

        /// <summary>
        /// Elimina cualquier rastro de credenciales del texto libre. Ante la duda,
        /// redacta: es preferible una bitácora menos detallada que una que filtre.
        /// </summary>
        internal static string? Sanear(string? texto)
        {
            if (string.IsNullOrWhiteSpace(texto)) return texto;

            var limpio = PatronSecretos.Replace(texto, m =>
            {
                var clave = m.Value.Split(new[] { ':', '=' }, 2)[0];
                return $"{clave}=[REDACTADO]";
            });

            limpio = PatronTarjeta.Replace(limpio, "[REDACTADO-NUMERO]");
            limpio = PatronTokenLargo.Replace(limpio, "[REDACTADO-TOKEN]");

            return limpio;
        }

        private static string? Truncar(string? valor, int max)
        {
            if (string.IsNullOrEmpty(valor)) return valor;
            return valor.Length <= max ? valor : valor.Substring(0, max);
        }
    }
}
