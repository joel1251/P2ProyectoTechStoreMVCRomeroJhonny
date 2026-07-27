using System.Globalization;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;
using TechStoreMVC.Models;

namespace TechStoreMVC.Services.Pagos
{
    /// <summary>
    /// Integración con PayPal REST v2 en ambiente Sandbox.
    ///
    /// Flujo: token OAuth2 (client_credentials) → crear orden CAPTURE →
    /// el comprador aprueba en PayPal → capturar.
    ///
    /// Credenciales: <c>Payments:PayPal:ClientId</c> y
    /// <c>Payments:PayPal:ClientSecret</c>, provistas por user-secrets,
    /// variables de entorno o secretos de Docker. Nunca se registran en logs
    /// ni en la bitácora de auditoría.
    ///
    /// Idempotencia: PayPal acepta la cabecera <c>PayPal-Request-Id</c>; se
    /// envía nuestra clave de idempotencia, de modo que un reintento con la
    /// misma clave devuelve la orden original en lugar de crear un segundo cobro.
    /// </summary>
    public class PayPalProveedorPago : IProveedorPago
    {
        private readonly IHttpClientFactory _httpFactory;
        private readonly PayPalOptions _options;
        private readonly ILogger<PayPalProveedorPago> _logger;

        // Cache del token: PayPal lo emite con ~9 h de vigencia.
        private static string? _tokenCache;
        private static DateTime _tokenExpira = DateTime.MinValue;
        private static readonly SemaphoreSlim _tokenLock = new(1, 1);

        public PayPalProveedorPago(
            IHttpClientFactory httpFactory,
            IOptions<PayPalOptions> options,
            ILogger<PayPalProveedorPago> logger)
        {
            _httpFactory = httpFactory;
            _options = options.Value;
            _logger = logger;
        }

        public string Nombre => ProveedorPago.PayPal;

        public string Descripcion => $"PayPal ({_options.Mode})";

        public bool EstaDisponible => _options.Enabled && _options.EstaConfigurado;

        public string? MotivoNoDisponible
        {
            get
            {
                if (!_options.Enabled) return "PayPal deshabilitado por configuracion.";
                if (!_options.EstaConfigurado)
                    return "Faltan Payments:PayPal:ClientId / ClientSecret (user-secrets, variables de entorno o secreto de Docker).";
                return null;
            }
        }

        // ── Token OAuth2 ──────────────────────────────────────────────────
        private async Task<string?> ObtenerTokenAsync(CancellationToken ct)
        {
            if (_tokenCache != null && DateTime.UtcNow < _tokenExpira)
                return _tokenCache;

            await _tokenLock.WaitAsync(ct);
            try
            {
                if (_tokenCache != null && DateTime.UtcNow < _tokenExpira)
                    return _tokenCache;

                var http = _httpFactory.CreateClient("paypal");
                var credenciales = Convert.ToBase64String(
                    Encoding.UTF8.GetBytes($"{_options.ClientId}:{_options.ClientSecret}"));

                using var req = new HttpRequestMessage(HttpMethod.Post, "/v1/oauth2/token")
                {
                    Content = new FormUrlEncodedContent(new[]
                    {
                        new KeyValuePair<string, string>("grant_type", "client_credentials")
                    })
                };
                req.Headers.Authorization = new AuthenticationHeaderValue("Basic", credenciales);

                using var resp = await http.SendAsync(req, ct);
                var cuerpo = await resp.Content.ReadAsStringAsync(ct);

                if (!resp.IsSuccessStatusCode)
                {
                    // Se registra el código HTTP, jamás el cuerpo (puede traer eco de credenciales).
                    _logger.LogError("PayPal: fallo de autenticacion OAuth2. HTTP {Codigo}", (int)resp.StatusCode);
                    return null;
                }

                using var doc = JsonDocument.Parse(cuerpo);
                var token = doc.RootElement.GetProperty("access_token").GetString();
                var expiraEn = doc.RootElement.TryGetProperty("expires_in", out var e) ? e.GetInt32() : 3000;

                _tokenCache = token;
                _tokenExpira = DateTime.UtcNow.AddSeconds(expiraEn - 60);
                return token;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "PayPal: excepcion obteniendo el token OAuth2");
                return null;
            }
            finally
            {
                _tokenLock.Release();
            }
        }

        // ── Crear orden ───────────────────────────────────────────────────
        public async Task<ResultadoCreacionPago> CrearOrdenAsync(
            decimal monto,
            string referenciaInterna,
            string claveIdempotencia,
            string urlRetorno,
            string urlCancelacion,
            CancellationToken ct = default)
        {
            if (!EstaDisponible)
                return ResultadoCreacionPago.Falla(MotivoNoDisponible ?? "PayPal no disponible.");

            var token = await ObtenerTokenAsync(ct);
            if (token == null)
                return ResultadoCreacionPago.Falla("No fue posible autenticarse con PayPal Sandbox.");

            var cuerpo = new
            {
                intent = "CAPTURE",
                purchase_units = new[]
                {
                    new
                    {
                        reference_id = referenciaInterna,
                        custom_id = referenciaInterna,
                        description = $"TechStore pedido {referenciaInterna}",
                        amount = new
                        {
                            currency_code = _options.Currency,
                            value = monto.ToString("F2", CultureInfo.InvariantCulture)
                        }
                    }
                },
                payment_source = new
                {
                    paypal = new
                    {
                        experience_context = new
                        {
                            return_url = urlRetorno,
                            cancel_url = urlCancelacion,
                            user_action = "PAY_NOW",
                            shipping_preference = "NO_SHIPPING"
                        }
                    }
                }
            };

            try
            {
                var http = _httpFactory.CreateClient("paypal");
                using var req = new HttpRequestMessage(HttpMethod.Post, "/v2/checkout/orders")
                {
                    Content = new StringContent(JsonSerializer.Serialize(cuerpo), Encoding.UTF8, "application/json")
                };
                req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
                req.Headers.Add("PayPal-Request-Id", claveIdempotencia);   // idempotencia del proveedor

                using var resp = await http.SendAsync(req, ct);
                var texto = await resp.Content.ReadAsStringAsync(ct);

                if (!resp.IsSuccessStatusCode)
                {
                    _logger.LogError("PayPal: creacion de orden fallida. HTTP {Codigo}", (int)resp.StatusCode);
                    return ResultadoCreacionPago.Falla(
                        $"PayPal rechazo la creacion de la orden (HTTP {(int)resp.StatusCode}).");
                }

                using var doc = JsonDocument.Parse(texto);
                var raiz = doc.RootElement;
                var ordenId = raiz.GetProperty("id").GetString();
                var estado = raiz.TryGetProperty("status", out var s) ? s.GetString() : null;

                // El enlace de aprobación se llama "payer-action" cuando se envía
                // payment_source.paypal, y "approve" en el flujo clásico.
                string? urlAprobacion = null;
                if (raiz.TryGetProperty("links", out var links))
                {
                    foreach (var link in links.EnumerateArray())
                    {
                        if (!link.TryGetProperty("rel", out var rel)) continue;
                        var nombreRel = rel.GetString();
                        if (string.Equals(nombreRel, "payer-action", StringComparison.OrdinalIgnoreCase) ||
                            string.Equals(nombreRel, "approve", StringComparison.OrdinalIgnoreCase))
                        {
                            urlAprobacion = link.GetProperty("href").GetString();
                            break;
                        }
                    }
                }

                if (string.IsNullOrEmpty(ordenId))
                    return ResultadoCreacionPago.Falla("PayPal no devolvio un identificador de orden.");

                return ResultadoCreacionPago.Ok(ordenId, urlAprobacion, $"Orden PayPal creada en estado {estado}.");
            }
            catch (TaskCanceledException)
            {
                return ResultadoCreacionPago.Falla("PayPal no respondio a tiempo. Intenta nuevamente.");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "PayPal: excepcion creando la orden");
                return ResultadoCreacionPago.Falla("Error de comunicacion con PayPal.");
            }
        }

        // ── Capturar ──────────────────────────────────────────────────────
        public async Task<ResultadoCapturaPago> CapturarAsync(
            string referenciaExterna,
            decimal montoEsperado,
            string claveIdempotencia,
            CancellationToken ct = default)
        {
            if (!EstaDisponible)
                return ResultadoCapturaPago.Falla(MotivoNoDisponible ?? "PayPal no disponible.");

            var token = await ObtenerTokenAsync(ct);
            if (token == null)
                return ResultadoCapturaPago.Falla("No fue posible autenticarse con PayPal Sandbox.");

            try
            {
                var http = _httpFactory.CreateClient("paypal");
                using var req = new HttpRequestMessage(
                    HttpMethod.Post, $"/v2/checkout/orders/{referenciaExterna}/capture")
                {
                    Content = new StringContent("{}", Encoding.UTF8, "application/json")
                };
                req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
                req.Headers.Add("PayPal-Request-Id", claveIdempotencia);

                using var resp = await http.SendAsync(req, ct);
                var texto = await resp.Content.ReadAsStringAsync(ct);

                if (!resp.IsSuccessStatusCode)
                {
                    _logger.LogWarning("PayPal: captura rechazada. HTTP {Codigo}", (int)resp.StatusCode);
                    return ResultadoCapturaPago.Falla(
                        $"PayPal rechazo la captura (HTTP {(int)resp.StatusCode}).", referenciaExterna);
                }

                using var doc = JsonDocument.Parse(texto);
                var raiz = doc.RootElement;
                var estado = raiz.TryGetProperty("status", out var s) ? s.GetString() : null;

                if (!string.Equals(estado, "COMPLETED", StringComparison.OrdinalIgnoreCase))
                    return ResultadoCapturaPago.Falla(
                        $"PayPal devolvio el estado {estado} en lugar de COMPLETED.", referenciaExterna);

                // Monto realmente capturado (verificacion contra el total del pedido)
                decimal capturado = 0m;
                string moneda = _options.Currency;

                if (raiz.TryGetProperty("purchase_units", out var unidades))
                {
                    foreach (var unidad in unidades.EnumerateArray())
                    {
                        if (!unidad.TryGetProperty("payments", out var pagos)) continue;
                        if (!pagos.TryGetProperty("captures", out var capturas)) continue;

                        foreach (var captura in capturas.EnumerateArray())
                        {
                            if (!captura.TryGetProperty("amount", out var importe)) continue;
                            var valor = importe.GetProperty("value").GetString();
                            moneda = importe.TryGetProperty("currency_code", out var cc)
                                ? cc.GetString() ?? moneda : moneda;
                            if (decimal.TryParse(valor, NumberStyles.Any, CultureInfo.InvariantCulture, out var v))
                                capturado += v;
                        }
                    }
                }

                return ResultadoCapturaPago.Ok(referenciaExterna, capturado, moneda, "Captura PayPal COMPLETED.");
            }
            catch (TaskCanceledException)
            {
                return ResultadoCapturaPago.Falla("PayPal no respondio a tiempo durante la captura.", referenciaExterna);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "PayPal: excepcion capturando la orden");
                return ResultadoCapturaPago.Falla("Error de comunicacion con PayPal en la captura.", referenciaExterna);
            }
        }

        /// <summary>
        /// PayPal no expone cancelación explícita de una orden sin capturar: las
        /// órdenes abandonadas caducan solas. Devolvemos true para que el checkout
        /// marque la venta como cancelada y libere el stock inmediatamente.
        /// </summary>
        public Task<bool> CancelarAsync(string referenciaExterna, CancellationToken ct = default)
            => Task.FromResult(true);
    }
}
