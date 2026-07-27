using System.Security.Cryptography;
using System.Text;

namespace TechStoreMVC.Services
{
    /// <summary>
    /// Implementación de TOTP (RFC 6238) sobre HMAC-SHA1, 6 dígitos y pasos de
    /// 30 s: exactamente el perfil que usan Google Authenticator, Microsoft
    /// Authenticator y Authy.
    ///
    /// Se implementa dentro del proyecto —en lugar de delegar en el proveedor
    /// por defecto de Identity— porque el requisito exige custodiar el secreto
    /// cifrado con Data Protection y controlar explícitamente la tolerancia de
    /// reloj y la reutilización de códigos.
    /// </summary>
    public static class TotpGenerador
    {
        public const int DigitosPorDefecto = 6;
        public const int SegundosPorPaso = 30;

        /// <summary>
        /// Tolerancia de reloj: ±1 paso (±30 s). Es el compromiso recomendado
        /// por la RFC: absorbe la deriva normal de un teléfono sin ampliar de
        /// forma apreciable la ventana de un atacante.
        /// </summary>
        public const int VentanaPasos = 1;

        private static readonly char[] AlfabetoBase32 =
            "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567".ToCharArray();

        /// <summary>Genera un secreto aleatorio de 160 bits en Base32.</summary>
        public static string GenerarSecretoBase32(int bytes = 20)
        {
            var buffer = RandomNumberGenerator.GetBytes(bytes);
            return CodificarBase32(buffer);
        }

        /// <summary>Paso de tiempo TOTP correspondiente a un instante UTC.</summary>
        public static long CalcularPaso(DateTime utc)
            => (long)Math.Floor((utc - DateTime.UnixEpoch).TotalSeconds / SegundosPorPaso);

        /// <summary>Calcula el código de un paso concreto.</summary>
        public static string GenerarCodigo(string secretoBase32, long paso, int digitos = DigitosPorDefecto)
        {
            var clave = DecodificarBase32(secretoBase32);
            var contador = BitConverter.GetBytes(paso);
            if (BitConverter.IsLittleEndian) Array.Reverse(contador);

            using var hmac = new HMACSHA1(clave);
            var hash = hmac.ComputeHash(contador);

            // Truncamiento dinámico definido por la RFC 4226.
            var offset = hash[^1] & 0x0F;
            var binario = ((hash[offset] & 0x7F) << 24)
                        | ((hash[offset + 1] & 0xFF) << 16)
                        | ((hash[offset + 2] & 0xFF) << 8)
                        | (hash[offset + 3] & 0xFF);

            var modulo = (int)Math.Pow(10, digitos);
            return (binario % modulo).ToString().PadLeft(digitos, '0');
        }

        /// <summary>
        /// Valida un código dentro de la ventana de tolerancia.
        /// </summary>
        /// <param name="pasoUsado">Paso en que se encontró el código.</param>
        /// <param name="desfasePasos">
        /// Desfase respecto al paso actual: 0 = reloj sincronizado, -1 = el
        /// dispositivo va atrasado, +1 = adelantado. Se persiste para poder
        /// diagnosticar relojes desincronizados.
        /// </param>
        /// <param name="pasoMinimoAceptado">
        /// Corta la reutilización: se rechaza cualquier paso menor o igual al
        /// último ya consumido por este usuario (anti-replay).
        /// </param>
        public static bool ValidarCodigo(
            string secretoBase32,
            string codigo,
            DateTime utcAhora,
            out long pasoUsado,
            out int desfasePasos,
            long pasoMinimoAceptado = 0,
            int digitos = DigitosPorDefecto,
            int ventana = VentanaPasos)
        {
            pasoUsado = 0;
            desfasePasos = 0;

            if (string.IsNullOrWhiteSpace(codigo)) return false;

            codigo = codigo.Trim().Replace(" ", string.Empty);
            if (codigo.Length != digitos || !codigo.All(char.IsDigit)) return false;

            var pasoActual = CalcularPaso(utcAhora);

            for (var delta = -ventana; delta <= ventana; delta++)
            {
                var paso = pasoActual + delta;
                if (paso <= pasoMinimoAceptado) continue;   // ya consumido

                var esperado = GenerarCodigo(secretoBase32, paso, digitos);

                // Comparación en tiempo constante: no filtra información por
                // el tiempo de respuesta.
                if (CryptographicOperations.FixedTimeEquals(
                        Encoding.ASCII.GetBytes(esperado),
                        Encoding.ASCII.GetBytes(codigo)))
                {
                    pasoUsado = paso;
                    desfasePasos = delta;
                    return true;
                }
            }

            return false;
        }

        /// <summary>URI otpauth:// que consumen las apps autenticadoras y el QR.</summary>
        public static string ConstruirUriOtpAuth(string emisor, string cuenta, string secretoBase32)
        {
            var emisorCodificado = Uri.EscapeDataString(emisor);
            var cuentaCodificada = Uri.EscapeDataString(cuenta);
            return $"otpauth://totp/{emisorCodificado}:{cuentaCodificada}" +
                   $"?secret={secretoBase32}&issuer={emisorCodificado}" +
                   $"&algorithm=SHA1&digits={DigitosPorDefecto}&period={SegundosPorPaso}";
        }

        // ── Base32 (RFC 4648, sin relleno) ────────────────────────────────

        internal static string CodificarBase32(byte[] datos)
        {
            var sb = new StringBuilder();
            int buffer = 0, bits = 0;

            foreach (var b in datos)
            {
                buffer = (buffer << 8) | b;
                bits += 8;
                while (bits >= 5)
                {
                    sb.Append(AlfabetoBase32[(buffer >> (bits - 5)) & 31]);
                    bits -= 5;
                }
            }

            if (bits > 0)
                sb.Append(AlfabetoBase32[(buffer << (5 - bits)) & 31]);

            return sb.ToString();
        }

        internal static byte[] DecodificarBase32(string texto)
        {
            texto = texto.TrimEnd('=').Replace(" ", string.Empty).ToUpperInvariant();

            var salida = new List<byte>(texto.Length * 5 / 8);
            int buffer = 0, bits = 0;

            foreach (var c in texto)
            {
                var valor = Array.IndexOf(AlfabetoBase32, c);
                if (valor < 0) throw new FormatException("El secreto TOTP no es Base32 valido.");

                buffer = (buffer << 5) | valor;
                bits += 5;

                if (bits >= 8)
                {
                    salida.Add((byte)((buffer >> (bits - 8)) & 0xFF));
                    bits -= 8;
                }
            }

            return salida.ToArray();
        }
    }
}
