using System.Diagnostics;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using TechStoreMVC.Data;
using TechStoreMVC.Models;

namespace TechStoreMVC.Services
{
    /// <summary>
    /// Integración con Ollama (modelo de lenguaje local).
    ///
    /// FUNCIÓN ÚTIL Y DEMOSTRABLE: el modelo no responde "al aire". Ambas
    /// funciones construyen el prompt a partir de consultas LINQ reales sobre la
    /// base —precios, stock, unidades vendidas, ticket promedio— y le piden al
    /// modelo que redacte sobre esos datos. Así la salida es verificable contra
    /// la base durante la defensa.
    ///
    /// DEGRADACIÓN CONTROLADA: si Ollama no está levantado, no responde a
    /// tiempo o el modelo no está descargado, se devuelve
    /// <c>ServicioNoDisponible</c> con un mensaje accionable. La aplicación
    /// nunca lanza una excepción hacia el usuario ni queda bloqueada esperando.
    /// </summary>
    public class OllamaService : IOllamaService
    {
        private readonly IHttpClientFactory _httpFactory;
        private readonly AppDbContext _context;
        private readonly OllamaOptions _options;
        private readonly IAuditService _auditoria;
        private readonly ILogger<OllamaService> _logger;

        public OllamaService(
            IHttpClientFactory httpFactory,
            AppDbContext context,
            IOptions<OllamaOptions> options,
            IAuditService auditoria,
            ILogger<OllamaService> logger)
        {
            _httpFactory = httpFactory;
            _context = context;
            _options = options.Value;
            _auditoria = auditoria;
            _logger = logger;
        }

        // ── Estado ────────────────────────────────────────────────────────
        public async Task<EstadoOllama> ObtenerEstadoAsync(CancellationToken ct = default)
        {
            if (!_options.Enabled)
                return new EstadoOllama(false, _options.BaseUrl, _options.Model,
                    "La integracion con Ollama esta deshabilitada por configuracion (Ollama:Enabled=false).",
                    Array.Empty<string>());

            try
            {
                var http = _httpFactory.CreateClient("ollama");
                using var resp = await http.GetAsync("/api/tags", ct);

                if (!resp.IsSuccessStatusCode)
                    return new EstadoOllama(false, _options.BaseUrl, _options.Model,
                        $"Ollama respondio HTTP {(int)resp.StatusCode}.", Array.Empty<string>());

                var texto = await resp.Content.ReadAsStringAsync(ct);
                using var doc = JsonDocument.Parse(texto);

                var modelos = new List<string>();
                if (doc.RootElement.TryGetProperty("models", out var lista))
                {
                    foreach (var m in lista.EnumerateArray())
                    {
                        if (m.TryGetProperty("name", out var nombre))
                        {
                            var valor = nombre.GetString();
                            if (!string.IsNullOrWhiteSpace(valor)) modelos.Add(valor);
                        }
                    }
                }

                var instalado = modelos.Any(m =>
                    m.Equals(_options.Model, StringComparison.OrdinalIgnoreCase) ||
                    m.StartsWith(_options.Model + ":", StringComparison.OrdinalIgnoreCase));

                var mensaje = instalado
                    ? $"Ollama disponible en {_options.BaseUrl} con el modelo '{_options.Model}'."
                    : $"Ollama esta activo pero el modelo '{_options.Model}' no esta descargado. " +
                      $"Ejecuta: ollama pull {_options.Model}";

                return new EstadoOllama(instalado, _options.BaseUrl, _options.Model, mensaje, modelos);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Ollama no esta accesible en {BaseUrl}", _options.BaseUrl);
                return new EstadoOllama(false, _options.BaseUrl, _options.Model,
                    $"No se pudo contactar a Ollama en {_options.BaseUrl}. " +
                    "Verifica que el servicio este ejecutandose (ollama serve).",
                    Array.Empty<string>());
            }
        }

        // ── Ficha comercial de un producto ────────────────────────────────
        public async Task<RespuestaIa> GenerarFichaProductoAsync(int productoId, CancellationToken ct = default)
        {
            var producto = await _context.Productos
                .AsNoTracking()
                .Include(p => p.Categoria)
                .Include(p => p.Proveedor)
                .Include(p => p.Garantia)
                .FirstOrDefaultAsync(p => p.Id == productoId, ct);

            if (producto == null)
                return new RespuestaIa(false, null, "El producto no existe o esta inactivo.");

            // Datos reales para anclar la respuesta del modelo.
            var unidadesVendidas = await _context.DetalleVentas
                .Where(d => d.ProductoId == productoId)
                .SumAsync(d => (int?)d.Cantidad, ct) ?? 0;

            var prompt = $"""
                Eres el redactor comercial de TechStore, una tienda de tecnologia en Ecuador.
                Escribe en espanol neutro una ficha de producto breve para la tienda en linea.

                Usa EXCLUSIVAMENTE estos datos reales del catalogo:
                - Producto: {producto.Nombre}
                - Categoria: {producto.Categoria?.Nombre ?? "sin categoria"}
                - Proveedor: {producto.Proveedor?.Nombre ?? "sin proveedor"}
                - Precio de venta: {producto.Precio:F2} USD
                - Stock disponible: {producto.Stock} unidades
                - Garantia: {producto.Garantia?.Nombre ?? "sin garantia"} ({producto.Garantia?.Meses ?? 0} meses)
                - Unidades vendidas historicamente: {unidadesVendidas}

                Formato de la respuesta, sin encabezados de markdown:
                1. Un titulo comercial de una linea.
                2. Un parrafo de maximo 60 palabras.
                3. Tres vinetas con beneficios, cada una de maximo 12 palabras.

                No inventes especificaciones tecnicas que no aparezcan arriba.
                No menciones precios ni descuentos distintos de los indicados.
                """;

            var respuesta = await GenerarAsync(prompt, ct);

            await _auditoria.RegistrarAsync(
                AccionAuditoria.ConsultaIa,
                respuesta.Exito ? ResultadoAuditoria.Exito : ResultadoAuditoria.Fallo,
                "Producto", productoId.ToString(),
                $"Ficha comercial generada con Ollama modelo '{_options.Model}'. " +
                (respuesta.Exito ? $"Latencia {respuesta.MilisegundosRespuesta} ms." : $"Error: {respuesta.Error}"));

            return respuesta;
        }

        // ── Resumen del desempeño comercial ───────────────────────────────
        public async Task<RespuestaIa> ResumirDesempenoComercialAsync(CancellationToken ct = default)
        {
            // Solo cuentan las ventas efectivamente pagadas: las pendientes o
            // canceladas no son ingreso.
            var ventasPagadas = _context.Ventas.Where(v => v.Estado == EstadoVenta.Pagada);

            var totalVentas = await ventasPagadas.CountAsync(ct);
            var facturado = await ventasPagadas.SumAsync(v => (decimal?)v.Total, ct) ?? 0m;
            var ticket = totalVentas > 0 ? facturado / totalVentas : 0m;

            var topProductos = await _context.DetalleVentas
                .Where(d => d.Venta!.Estado == EstadoVenta.Pagada)
                .GroupBy(d => d.Producto!.Nombre)
                .Select(g => new { Producto = g.Key, Unidades = g.Sum(x => x.Cantidad) })
                .OrderByDescending(x => x.Unidades)
                .Take(5)
                .ToListAsync(ct);

            var stockCritico = await _context.Productos
                .Where(p => p.Stock <= 5)
                .OrderBy(p => p.Stock)
                .Select(p => new { p.Nombre, p.Stock })
                .Take(5)
                .ToListAsync(ct);

            var sb = new StringBuilder();
            sb.AppendLine("Eres analista comercial de TechStore. Analiza estas cifras reales del sistema");
            sb.AppendLine("y responde en espanol neutro, en maximo 150 palabras.");
            sb.AppendLine();
            sb.AppendLine("METRICAS (solo ventas en estado Pagada):");
            sb.AppendLine($"- Ventas pagadas: {totalVentas}");
            sb.AppendLine($"- Total facturado: {facturado:F2} USD");
            sb.AppendLine($"- Ticket promedio: {ticket:F2} USD");
            sb.AppendLine();
            sb.AppendLine("PRODUCTOS MAS VENDIDOS:");
            if (topProductos.Count == 0) sb.AppendLine("- (sin ventas registradas)");
            foreach (var p in topProductos) sb.AppendLine($"- {p.Producto}: {p.Unidades} unidades");
            sb.AppendLine();
            sb.AppendLine("STOCK CRITICO (5 unidades o menos):");
            if (stockCritico.Count == 0) sb.AppendLine("- (ningun producto en nivel critico)");
            foreach (var p in stockCritico) sb.AppendLine($"- {p.Nombre}: {p.Stock} unidades");
            sb.AppendLine();
            sb.AppendLine("Entrega: (1) un diagnostico de dos frases, (2) tres acciones concretas de");
            sb.AppendLine("reposicion o promocion. Cita solo las cifras dadas; no inventes datos.");

            var respuesta = await GenerarAsync(sb.ToString(), ct);

            await _auditoria.RegistrarAsync(
                AccionAuditoria.ConsultaIa,
                respuesta.Exito ? ResultadoAuditoria.Exito : ResultadoAuditoria.Fallo,
                "Reporte", "DesempenoComercial",
                $"Resumen comercial generado con Ollama modelo '{_options.Model}'. " +
                (respuesta.Exito ? $"Latencia {respuesta.MilisegundosRespuesta} ms." : $"Error: {respuesta.Error}"));

            return respuesta;
        }

        // ── Consulta Libre ────────────────────────────────────────────────
        public async Task<RespuestaIa> ChatLibreAsync(string mensaje, CancellationToken ct = default)
        {
            var respuesta = await GenerarAsync(mensaje, ct);

            await _auditoria.RegistrarAsync(
                AccionAuditoria.ConsultaIa,
                respuesta.Exito ? ResultadoAuditoria.Exito : ResultadoAuditoria.Fallo,
                "Chat Libre", "Generico",
                $"Consulta libre generada con Ollama modelo '{_options.Model}'. " +
                (respuesta.Exito ? $"Latencia {respuesta.MilisegundosRespuesta} ms." : $"Error: {respuesta.Error}"));

            return respuesta;
        }

        // ── Llamada al modelo ─────────────────────────────────────────────
        private async Task<RespuestaIa> GenerarAsync(string prompt, CancellationToken ct)
        {
            if (!_options.Enabled)
                return new RespuestaIa(false, null,
                    "La integracion con Ollama esta deshabilitada por configuracion.", true);

            var cronometro = Stopwatch.StartNew();

            var cuerpo = new
            {
                model = _options.Model,
                prompt,
                stream = false,
                options = new { temperature = 0.4, num_predict = 400 }
            };

            try
            {
                var http = _httpFactory.CreateClient("ollama");
                using var contenido = new StringContent(
                    JsonSerializer.Serialize(cuerpo), Encoding.UTF8, "application/json");

                using var resp = await http.PostAsync("/api/generate", contenido, ct);
                var texto = await resp.Content.ReadAsStringAsync(ct);
                cronometro.Stop();

                if (resp.StatusCode == System.Net.HttpStatusCode.NotFound)
                    return new RespuestaIa(false, null,
                        $"El modelo '{_options.Model}' no esta disponible en Ollama. " +
                        $"Ejecuta: ollama pull {_options.Model}", true, cronometro.ElapsedMilliseconds, _options.Model);

                if (!resp.IsSuccessStatusCode)
                    return new RespuestaIa(false, null,
                        $"Ollama respondio HTTP {(int)resp.StatusCode}.", true,
                        cronometro.ElapsedMilliseconds, _options.Model);

                using var doc = JsonDocument.Parse(texto);
                var salida = doc.RootElement.TryGetProperty("response", out var r) ? r.GetString() : null;

                if (string.IsNullOrWhiteSpace(salida))
                    return new RespuestaIa(false, null, "Ollama devolvio una respuesta vacia.",
                        false, cronometro.ElapsedMilliseconds, _options.Model);

                return new RespuestaIa(true, salida.Trim(), null, false,
                    cronometro.ElapsedMilliseconds, _options.Model);
            }
            catch (TaskCanceledException)
            {
                cronometro.Stop();
                _logger.LogWarning("Ollama supero el tiempo limite de {Segundos} s", _options.TimeoutSeconds);
                return new RespuestaIa(false, null,
                    $"Ollama no respondio en {_options.TimeoutSeconds} segundos. " +
                    "El modelo puede estar cargandose por primera vez; intenta nuevamente.",
                    true, cronometro.ElapsedMilliseconds, _options.Model);
            }
            catch (HttpRequestException ex)
            {
                cronometro.Stop();
                _logger.LogWarning(ex, "No se pudo contactar a Ollama en {BaseUrl}", _options.BaseUrl);
                return new RespuestaIa(false, null,
                    $"No hay conexion con Ollama en {_options.BaseUrl}. " +
                    "Levanta el servicio con 'ollama serve' y vuelve a intentarlo.",
                    true, cronometro.ElapsedMilliseconds, _options.Model);
            }
            catch (Exception ex)
            {
                cronometro.Stop();
                _logger.LogError(ex, "Error inesperado consultando Ollama");
                return new RespuestaIa(false, null,
                    "Ocurrio un error inesperado al consultar el asistente de IA.",
                    false, cronometro.ElapsedMilliseconds, _options.Model);
            }
        }
    }
}
