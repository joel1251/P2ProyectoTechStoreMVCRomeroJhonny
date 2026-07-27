namespace TechStoreMVC.Services.Pagos
{
    /// <summary>Resultado de crear una orden en el proveedor.</summary>
    public record ResultadoCreacionPago(
        bool Exito,
        string? ReferenciaExterna,
        string? UrlAprobacion,
        string? Mensaje,
        string? Error)
    {
        public static ResultadoCreacionPago Ok(string referencia, string? urlAprobacion, string? mensaje = null)
            => new(true, referencia, urlAprobacion, mensaje, null);

        public static ResultadoCreacionPago Falla(string error)
            => new(false, null, null, null, error);
    }

    /// <summary>Resultado de capturar (cobrar) una orden previamente creada.</summary>
    public record ResultadoCapturaPago(
        bool Aprobado,
        string? ReferenciaExterna,
        decimal MontoCapturado,
        string? Moneda,
        string? Mensaje,
        string? Error)
    {
        public static ResultadoCapturaPago Ok(string referencia, decimal monto, string moneda, string? mensaje = null)
            => new(true, referencia, monto, moneda, mensaje, null);

        public static ResultadoCapturaPago Falla(string error, string? referencia = null)
            => new(false, referencia, 0m, null, null, error);
    }

    /// <summary>
    /// Contrato común de las pasarelas. El checkout no conoce PayPal ni PayPhone:
    /// solo conoce esta interfaz, de modo que agregar un tercer proveedor no
    /// obliga a tocar la lógica de ventas ni la de stock.
    /// </summary>
    public interface IProveedorPago
    {
        /// <summary>PayPal | PayPhone | Simulada</summary>
        string Nombre { get; }

        /// <summary>Nombre legible para la interfaz.</summary>
        string Descripcion { get; }

        /// <summary>
        /// False cuando faltan credenciales o el proveedor está deshabilitado.
        /// La vista de checkout oculta los proveedores no disponibles en lugar
        /// de fallar en medio de una compra.
        /// </summary>
        bool EstaDisponible { get; }

        /// <summary>Motivo por el cual no está disponible (para diagnóstico y README).</summary>
        string? MotivoNoDisponible { get; }

        Task<ResultadoCreacionPago> CrearOrdenAsync(
            decimal monto,
            string referenciaInterna,
            string claveIdempotencia,
            string urlRetorno,
            string urlCancelacion,
            CancellationToken ct = default);

        Task<ResultadoCapturaPago> CapturarAsync(
            string referenciaExterna,
            decimal montoEsperado,
            string claveIdempotencia,
            CancellationToken ct = default);

        Task<bool> CancelarAsync(string referenciaExterna, CancellationToken ct = default);
    }
}
