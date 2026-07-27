using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using QRCoder;
using TechStoreMVC.Data;
using TechStoreMVC.Models;

namespace TechStoreMVC.Services
{
    /// <summary>
    /// Gestiona el segundo factor TOTP.
    ///
    /// PROTECCIÓN DEL SECRETO
    /// El secreto Base32 solo existe en claro durante la inscripción (para
    /// pintar el QR). En reposo se guarda cifrado con
    /// <see cref="IDataProtector"/>, cuyo anillo de llaves vive fuera de la base
    /// de datos, en un volumen dedicado. Robar un volcado de PostgreSQL no
    /// alcanza para clonar el segundo factor de nadie.
    ///
    /// VALIDACIÓN DE RELOJ
    /// Se acepta ±1 paso de 30 s y se registra el desfase observado. Un código
    /// ya consumido nunca se vuelve a aceptar dentro de su ventana
    /// (<c>UltimoPasoUsado</c>), lo que cierra la reutilización por captura de
    /// pantalla o phishing en tiempo real.
    ///
    /// CÓDIGOS DE RECUPERACIÓN
    /// Se muestran una única vez y se guardan solo como hash SHA-256. Cada uno
    /// se consume al usarse.
    /// </summary>
    public class MfaService : IMfaService
    {
        private const string PropositoProteccion = "TechStore.Mfa.Totp.v1";
        private const string Emisor = "TechStore";
        private const int CantidadCodigosRecuperacion = 8;

        private readonly AppDbContext _context;
        private readonly IDataProtector _protector;
        private readonly ILogger<MfaService> _logger;

        public MfaService(
            AppDbContext context,
            IDataProtectionProvider protectionProvider,
            ILogger<MfaService> logger)
        {
            _context = context;
            _protector = protectionProvider.CreateProtector(PropositoProteccion);
            _logger = logger;
        }

        public async Task<bool> EstaHabilitadoAsync(string usuarioId, CancellationToken ct = default)
            => await _context.UsuariosMfa.AnyAsync(m => m.UsuarioId == usuarioId && m.Habilitado, ct);

        // ── Inscripción ───────────────────────────────────────────────────
        public async Task<InscripcionMfa> IniciarInscripcionAsync(
            string usuarioId, string cuenta, CancellationToken ct = default)
        {
            var secreto = TotpGenerador.GenerarSecretoBase32();

            var registro = await _context.UsuariosMfa.FirstOrDefaultAsync(m => m.UsuarioId == usuarioId, ct);

            if (registro == null)
            {
                registro = new UsuarioMfa
                {
                    UsuarioId = usuarioId,
                    SecretoProtegido = _protector.Protect(secreto),
                    Habilitado = false,
                    FechaCreacion = DateTime.UtcNow
                };
                _context.UsuariosMfa.Add(registro);
            }
            else if (!registro.Habilitado)
            {
                // Reinscripción antes de confirmar: se rota el secreto.
                registro.SecretoProtegido = _protector.Protect(secreto);
                registro.UltimoPasoUsado = 0;
            }
            else
            {
                // Ya está activo: no se rota nada, se devuelve el secreto vigente
                // para que el usuario pueda re-escanear el QR en otro dispositivo.
                secreto = _protector.Unprotect(registro.SecretoProtegido);
            }

            await _context.SaveChangesAsync(ct);

            var uri = TotpGenerador.ConstruirUriOtpAuth(Emisor, cuenta, secreto);

            return new InscripcionMfa(FormatearParaLectura(secreto), uri, GenerarQrBase64(uri));
        }

        public async Task<ResultadoValidacionMfa> ConfirmarInscripcionAsync(
            string usuarioId, string codigo, CancellationToken ct = default)
        {
            var registro = await _context.UsuariosMfa.FirstOrDefaultAsync(m => m.UsuarioId == usuarioId, ct);
            if (registro == null)
                return ResultadoValidacionMfa.Falla("No hay una inscripcion MFA en curso. Vuelve a generar el codigo QR.");

            if (registro.Habilitado)
                return ResultadoValidacionMfa.Falla("El segundo factor ya estaba activo.");

            var resultado = ValidarContraSecreto(registro, codigo);
            if (!resultado.Valido) return resultado;

            registro.Habilitado = true;
            registro.FechaActivacion = DateTime.UtcNow;
            registro.FechaDesactivacion = null;
            await _context.SaveChangesAsync(ct);

            return resultado;
        }

        // ── Validación en el login ────────────────────────────────────────
        public async Task<ResultadoValidacionMfa> ValidarCodigoAsync(
            string usuarioId, string codigo, CancellationToken ct = default)
        {
            var registro = await _context.UsuariosMfa
                .FirstOrDefaultAsync(m => m.UsuarioId == usuarioId && m.Habilitado, ct);

            if (registro == null)
                return ResultadoValidacionMfa.Falla("Este usuario no tiene segundo factor activo.");

            // Los códigos de recuperación son más largos y llevan guion.
            if (codigo.Contains('-') || codigo.Trim().Length > TotpGenerador.DigitosPorDefecto)
            {
                if (ConsumirCodigoRecuperacion(registro, codigo))
                {
                    await _context.SaveChangesAsync(ct);
                    return ResultadoValidacionMfa.Ok(0, recuperacion: true);
                }
                return ResultadoValidacionMfa.Falla("Codigo de recuperacion invalido o ya utilizado.");
            }

            var resultado = ValidarContraSecreto(registro, codigo);
            await _context.SaveChangesAsync(ct);
            return resultado;
        }

        // ── Desactivación ─────────────────────────────────────────────────
        public async Task<ResultadoValidacionMfa> DesactivarAsync(
            string usuarioId, string codigo, CancellationToken ct = default)
        {
            var registro = await _context.UsuariosMfa
                .FirstOrDefaultAsync(m => m.UsuarioId == usuarioId && m.Habilitado, ct);

            if (registro == null)
                return ResultadoValidacionMfa.Falla("El segundo factor no esta activo.");

            // Apagar el segundo factor exige demostrar que se sigue teniendo el
            // dispositivo: si no, bastaría con robar la sesión.
            var resultado = ValidarContraSecreto(registro, codigo);
            if (!resultado.Valido)
            {
                await _context.SaveChangesAsync(ct);
                return resultado;
            }

            registro.Habilitado = false;
            registro.FechaDesactivacion = DateTime.UtcNow;
            registro.CodigosRecuperacionHash = null;
            registro.CodigosRecuperacionRestantes = 0;
            await _context.SaveChangesAsync(ct);

            return resultado;
        }

        // ── Códigos de recuperación ───────────────────────────────────────
        public async Task<List<string>> RegenerarCodigosRecuperacionAsync(
            string usuarioId, CancellationToken ct = default)
        {
            var registro = await _context.UsuariosMfa
                .FirstOrDefaultAsync(m => m.UsuarioId == usuarioId && m.Habilitado, ct);

            if (registro == null) return new List<string>();

            var codigos = new List<string>();
            var hashes = new List<string>();

            for (var i = 0; i < CantidadCodigosRecuperacion; i++)
            {
                var codigo = GenerarCodigoRecuperacion();
                codigos.Add(codigo);
                hashes.Add(HashCodigo(codigo));
            }

            registro.CodigosRecuperacionHash = string.Join(';', hashes);
            registro.CodigosRecuperacionRestantes = codigos.Count;
            await _context.SaveChangesAsync(ct);

            return codigos;   // única vez que existen en claro
        }

        public async Task<int> CodigosRecuperacionRestantesAsync(string usuarioId, CancellationToken ct = default)
            => await _context.UsuariosMfa
                .Where(m => m.UsuarioId == usuarioId)
                .Select(m => m.CodigosRecuperacionRestantes)
                .FirstOrDefaultAsync(ct);

        // ── Internos ──────────────────────────────────────────────────────

        private ResultadoValidacionMfa ValidarContraSecreto(UsuarioMfa registro, string codigo)
        {
            string secreto;
            try
            {
                secreto = _protector.Unprotect(registro.SecretoProtegido);
            }
            catch (CryptographicException ex)
            {
                // Ocurre si se perdió el anillo de llaves de Data Protection.
                _logger.LogError(ex, "No se pudo descifrar el secreto MFA del usuario {UsuarioId}", registro.UsuarioId);
                return ResultadoValidacionMfa.Falla(
                    "No se pudo verificar el segundo factor. Contacta al administrador para reinscribir tu dispositivo.");
            }

            var valido = TotpGenerador.ValidarCodigo(
                secreto, codigo, DateTime.UtcNow,
                out var pasoUsado, out var desfase,
                pasoMinimoAceptado: registro.UltimoPasoUsado);

            if (!valido)
            {
                // Mensaje deliberadamente genérico: no se revela si el código era
                // correcto pero reutilizado, ni el desfase de reloj.
                return ResultadoValidacionMfa.Falla(
                    "Codigo invalido o expirado. Verifica que la hora de tu dispositivo este sincronizada.");
            }

            registro.UltimoPasoUsado = pasoUsado;      // anti-replay
            registro.UltimoDesfasePasos = desfase;     // diagnóstico de reloj
            return ResultadoValidacionMfa.Ok(desfase);
        }

        private static bool ConsumirCodigoRecuperacion(UsuarioMfa registro, string codigo)
        {
            if (string.IsNullOrWhiteSpace(registro.CodigosRecuperacionHash)) return false;

            var objetivo = HashCodigo(codigo.Trim().ToUpperInvariant());
            var hashes = registro.CodigosRecuperacionHash.Split(';', StringSplitOptions.RemoveEmptyEntries).ToList();

            var indice = hashes.FindIndex(h =>
                CryptographicOperations.FixedTimeEquals(
                    Encoding.ASCII.GetBytes(h), Encoding.ASCII.GetBytes(objetivo)));

            if (indice < 0) return false;

            hashes.RemoveAt(indice);   // un código de recuperación es de un solo uso
            registro.CodigosRecuperacionHash = hashes.Count > 0 ? string.Join(';', hashes) : null;
            registro.CodigosRecuperacionRestantes = hashes.Count;
            return true;
        }

        private static string GenerarCodigoRecuperacion()
        {
            const string alfabeto = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";   // sin caracteres ambiguos
            var buffer = RandomNumberGenerator.GetBytes(10);
            var sb = new StringBuilder();
            for (var i = 0; i < buffer.Length; i++)
            {
                if (i == 5) sb.Append('-');
                sb.Append(alfabeto[buffer[i] % alfabeto.Length]);
            }
            return sb.ToString();
        }

        private static string HashCodigo(string codigo)
            => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(codigo.Trim().ToUpperInvariant())));

        private static string GenerarQrBase64(string contenido)
        {
            using var generador = new QRCodeGenerator();
            using var datos = generador.CreateQrCode(contenido, QRCodeGenerator.ECCLevel.Q);
            var png = new PngByteQRCode(datos);
            return Convert.ToBase64String(png.GetGraphic(6));
        }

        /// <summary>Agrupa el secreto de 4 en 4 para poder teclearlo sin errores.</summary>
        private static string FormatearParaLectura(string secreto)
        {
            var sb = new StringBuilder();
            for (var i = 0; i < secreto.Length; i++)
            {
                if (i > 0 && i % 4 == 0) sb.Append(' ');
                sb.Append(secreto[i]);
            }
            return sb.ToString();
        }
    }
}
