using TechStoreMVC.Models;

namespace TechStoreMVC.Services.Pagos
{
    /// <summary>
    /// Pasarela local de laboratorio.
    ///
    /// No sustituye a PayPal ni a PayPhone: existe para poder demostrar y probar
    /// el ciclo completo de estados (aprobado, rechazado, cancelado, reintento)
    /// sin depender de credenciales externas ni de conectividad, que es
    /// justamente lo que se necesita durante la defensa y en las pruebas
    /// automatizadas.
    ///
    /// Recorre exactamente el mismo contrato <see cref="IProveedorPago"/> que las
    /// pasarelas reales, de modo que el código de checkout que se prueba con ella
    /// es el mismo que corre contra PayPal.
    /// </summary>
    public class SimuladaProveedorPago : IProveedorPago
    {
        private readonly ILogger<SimuladaProveedorPago> _logger;

        public SimuladaProveedorPago(ILogger<SimuladaProveedorPago> logger)
        {
            _logger = logger;
        }

        public string Nombre => ProveedorPago.Simulada;

        public string Descripcion => "Pasarela simulada (laboratorio)";

        public bool EstaDisponible => true;

        public string? MotivoNoDisponible => null;

        public Task<ResultadoCreacionPago> CrearOrdenAsync(
            decimal monto,
            string referenciaInterna,
            string claveIdempotencia,
            string urlRetorno,
            string urlCancelacion,
            CancellationToken ct = default)
        {
            // La referencia se deriva de la clave de idempotencia: reintentar con
            // la misma clave produce la misma referencia, igual que en PayPal.
            var referencia = $"SIM-{referenciaInterna}-{claveIdempotencia[..8].ToUpperInvariant()}";

            _logger.LogInformation(
                "Pasarela simulada: orden {Referencia} creada por {Monto:F2}", referencia, monto);

            // La URL de aprobación es una vista propia que permite elegir
            // explícitamente entre aprobar y cancelar el pago.
            var url = $"/Pagos/Simulador?referencia={Uri.EscapeDataString(referencia)}" +
                      $"&retorno={Uri.EscapeDataString(urlRetorno)}" +
                      $"&cancelacion={Uri.EscapeDataString(urlCancelacion)}";

            return Task.FromResult(ResultadoCreacionPago.Ok(referencia, url, "Orden simulada creada."));
        }

        public Task<ResultadoCapturaPago> CapturarAsync(
            string referenciaExterna,
            decimal montoEsperado,
            string claveIdempotencia,
            CancellationToken ct = default)
        {
            // Referencias que empiezan por SIM-FAIL permiten ensayar el camino
            // de rechazo sin tocar la base de datos a mano.
            if (referenciaExterna.StartsWith("SIM-FAIL", StringComparison.OrdinalIgnoreCase))
                return Task.FromResult(ResultadoCapturaPago.Falla(
                    "La pasarela simulada rechazo el cobro (fondos insuficientes).", referenciaExterna));

            return Task.FromResult(ResultadoCapturaPago.Ok(
                referenciaExterna, montoEsperado, "USD", "Cobro simulado aprobado."));
        }

        public Task<bool> CancelarAsync(string referenciaExterna, CancellationToken ct = default)
            => Task.FromResult(true);
    }
}
