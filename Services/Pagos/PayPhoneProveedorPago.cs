using System.Globalization;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;
using TechStoreMVC.Models;

namespace TechStoreMVC.Services.Pagos
{
    /// <summary>
    /// Integración con la Cajita de Pagos (Botón de Pagos) de PayPhone.
    ///
    /// Flujo: <c>POST /api/button/Prepare</c> devuelve <c>paymentId</c> y
    /// <c>payWithCard</c> (URL del formulario). El comprador paga y PayPhone
    /// redirige a la URL de respuesta con <c>id</c> y <c>clientTransactionId</c>;
    /// entonces se confirma con <c>POST /api/button/V2/Confirm</c>.
    ///
    /// PayPhone maneja los montos en CENTAVOS enteros: 12,34 USD viaja como 1234.
    /// Además exige que <c>amount == amountWithoutTax + amountWithTax + tax +
    /// service + tip</c>; TechStore trabaja con precios sin desglose de IVA, así
    /// que todo el importe va en <c>amountWithoutTax</c>.
    ///
    /// Credenciales: <c>Payments:PayPhone:Token</c> y
    /// <c>Payments:PayPhone:StoreId</c>, siempre desde secretos externos.
    ///
    /// NOTA DE AMBIENTE: PayPhone no publica un sandbox abierto; las credenciales
    /// de prueba se emiten por solicitud al comercio. Sin ellas el proveedor se
    /// reporta como no disponible y el checkout simplemente no lo ofrece.
    /// </summary>
    public class PayPhoneProveedorPago : IProveedorPago
    {
        private readonly IHttpClientFactory _httpFactory;
        private readonly PayPhoneOptions _options;
        private readonly ILogger<PayPhoneProveedorPago> _logger;

        public PayPhoneProveedorPago(
            IHttpClientFactory httpFactory,
            IOptions<PayPhoneOptions> options,
            ILogger<PayPhoneProveedorPago> logger)
        {
            _httpFactory = httpFactory;
            _options = options.Value;
            _logger = logger;
        }

        public string Nombre => ProveedorPago.PayPhone;

        public string Descripcion => $"PayPhone ({_options.Mode})";

        public bool EstaDisponible => _options.Enabled && _options.EstaConfigurado;

        public string? MotivoNoDisponible
        {
            get
            {
                if (!_options.Enabled) return "PayPhone deshabilitado por configuracion.";
                if (!_options.EstaConfigurado)
                    return "Faltan Payments:PayPhone:Token / StoreId (user-secrets, variables de entorno o secreto de Docker).";
                return null;
            }
        }

        /// <summary>Convierte 12,34 USD en 1234 centavos, redondeando a 2 decimales.</summary>
        private static int ACentavos(decimal monto)
            => (int)decimal.Round(monto * 100m, 0, MidpointRounding.AwayFromZero);

        public async Task<ResultadoCreacionPago> CrearOrdenAsync(
            decimal monto,
            string referenciaInterna,
            string claveIdempotencia,
            string urlRetorno,
            string urlCancelacion,
            CancellationToken ct = default)
        {
            if (!EstaDisponible)
                return ResultadoCreacionPago.Falla(MotivoNoDisponible ?? "PayPhone no disponible.");

            var centavos = ACentavos(monto);

            var cuerpo = new
            {
                amount = centavos,
                amountWithoutTax = centavos,
                amountWithTax = 0,
                tax = 0,
                service = 0,
                tip = 0,
                currency = _options.Currency,
                // clientTransactionId es la clave de idempotencia de PayPhone:
                // repetir la misma cadena no genera un segundo cobro.
                clientTransactionId = claveIdempotencia,
                storeId = _options.StoreId,
                reference = $"TechStore pedido {referenciaInterna}",
                responseUrl = urlRetorno,
                cancellationUrl = urlCancelacion
            };

            try
            {
                var http = _httpFactory.CreateClient("payphone");
                using var req = new HttpRequestMessage(HttpMethod.Post, "/api/button/Prepare")
                {
                    Content = new StringContent(JsonSerializer.Serialize(cuerpo), Encoding.UTF8, "application/json")
                };
                req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _options.Token);

                using var resp = await http.SendAsync(req, ct);
                var texto = await resp.Content.ReadAsStringAsync(ct);

                if (!resp.IsSuccessStatusCode)
                {
                    _logger.LogError("PayPhone: Prepare fallido. HTTP {Codigo}", (int)resp.StatusCode);
                    return ResultadoCreacionPago.Falla(
                        $"PayPhone rechazo la preparacion del pago (HTTP {(int)resp.StatusCode}).");
                }

                using var doc = JsonDocument.Parse(texto);
                var raiz = doc.RootElement;

                var paymentId = raiz.TryGetProperty("paymentId", out var pid)
                    ? (pid.ValueKind == JsonValueKind.Number ? pid.GetInt64().ToString() : pid.GetString())
                    : null;

                var urlPago = raiz.TryGetProperty("payWithCard", out var pwc) ? pwc.GetString() : null;
                urlPago ??= raiz.TryGetProperty("payWithPayPhone", out var pwp) ? pwp.GetString() : null;

                if (string.IsNullOrEmpty(paymentId))
                    return ResultadoCreacionPago.Falla("PayPhone no devolvio paymentId.");

                return ResultadoCreacionPago.Ok(paymentId, urlPago, "Pago PayPhone preparado.");
            }
            catch (TaskCanceledException)
            {
                return ResultadoCreacionPago.Falla("PayPhone no respondio a tiempo. Intenta nuevamente.");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "PayPhone: excepcion en Prepare");
                return ResultadoCreacionPago.Falla("Error de comunicacion con PayPhone.");
            }
        }

        /// <summary>
        /// Confirma la transacción. <paramref name="referenciaExterna"/> es el
        /// <c>id</c> que PayPhone devuelve en la URL de respuesta.
        /// </summary>
        public async Task<ResultadoCapturaPago> CapturarAsync(
            string referenciaExterna,
            decimal montoEsperado,
            string claveIdempotencia,
            CancellationToken ct = default)
        {
            if (!EstaDisponible)
                return ResultadoCapturaPago.Falla(MotivoNoDisponible ?? "PayPhone no disponible.");

            if (!long.TryParse(referenciaExterna, out var idTransaccion))
                return ResultadoCapturaPago.Falla("Identificador de transaccion PayPhone invalido.", referenciaExterna);

            var cuerpo = new
            {
                id = idTransaccion,
                clientTxId = claveIdempotencia
            };

            try
            {
                var http = _httpFactory.CreateClient("payphone");
                using var req = new HttpRequestMessage(HttpMethod.Post, "/api/button/V2/Confirm")
                {
                    Content = new StringContent(JsonSerializer.Serialize(cuerpo), Encoding.UTF8, "application/json")
                };
                req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _options.Token);

                using var resp = await http.SendAsync(req, ct);
                var texto = await resp.Content.ReadAsStringAsync(ct);

                if (!resp.IsSuccessStatusCode)
                {
                    _logger.LogWarning("PayPhone: Confirm fallido. HTTP {Codigo}", (int)resp.StatusCode);
                    return ResultadoCapturaPago.Falla(
                        $"PayPhone rechazo la confirmacion (HTTP {(int)resp.StatusCode}).", referenciaExterna);
                }

                using var doc = JsonDocument.Parse(texto);
                var raiz = doc.RootElement;

                // transactionStatus: Approved | Canceled | Pending
                var estado = raiz.TryGetProperty("transactionStatus", out var st) ? st.GetString() : null;
                if (!string.Equals(estado, "Approved", StringComparison.OrdinalIgnoreCase))
                {
                    var mensaje = raiz.TryGetProperty("message", out var m) ? m.GetString() : null;
                    return ResultadoCapturaPago.Falla(
                        $"PayPhone reporto la transaccion como {estado ?? "desconocida"}. {mensaje}".Trim(),
                        referenciaExterna);
                }

                decimal capturado = montoEsperado;
                if (raiz.TryGetProperty("amount", out var importe) && importe.ValueKind == JsonValueKind.Number)
                    capturado = importe.GetInt64() / 100m;   // PayPhone responde en centavos

                var moneda = raiz.TryGetProperty("currency", out var cur)
                    ? cur.GetString() ?? _options.Currency
                    : _options.Currency;

                return ResultadoCapturaPago.Ok(referenciaExterna, capturado, moneda, "Transaccion PayPhone aprobada.");
            }
            catch (TaskCanceledException)
            {
                return ResultadoCapturaPago.Falla("PayPhone no respondio a tiempo en la confirmacion.", referenciaExterna);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "PayPhone: excepcion en Confirm");
                return ResultadoCapturaPago.Falla("Error de comunicacion con PayPhone en la confirmacion.", referenciaExterna);
            }
        }

        /// <summary>
        /// Una transacción PayPhone preparada y no confirmada caduca sola. Se
        /// devuelve true para que el checkout libere el stock de inmediato.
        /// </summary>
        public Task<bool> CancelarAsync(string referenciaExterna, CancellationToken ct = default)
            => Task.FromResult(true);
    }
}
