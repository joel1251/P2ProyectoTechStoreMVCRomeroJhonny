using TechStoreMVC.ViewModels;

namespace TechStoreMVC.Services
{
    public interface ICheckoutService
    {
        /// <summary>
        /// Construye el resumen del pedido revalorizando cada línea contra la
        /// base de datos. Es una operación de SOLO LECTURA: se puede invocar
        /// desde un GET sin efectos secundarios.
        /// </summary>
        Task<ResumenCheckoutViewModel> PrepararResumenAsync(
            string userId, CarritoViewModel carrito, string claveIdempotencia, CancellationToken ct = default);

        /// <summary>
        /// Crea (o recupera, si la clave ya existía) la venta pendiente, reserva
        /// el stock de forma atómica y abre la orden en la pasarela.
        /// </summary>
        Task<ResultadoIniciarPago> IniciarPagoAsync(
            string userId,
            CarritoViewModel carrito,
            int metodoPagoId,
            string proveedor,
            string claveIdempotencia,
            string urlRetorno,
            string urlCancelacion,
            CancellationToken ct = default);

        /// <summary>
        /// Captura el cobro y cierra la venta. Es idempotente: invocarla dos
        /// veces sobre una venta ya pagada devuelve éxito sin cobrar de nuevo.
        /// </summary>
        Task<ResultadoConfirmarPago> ConfirmarPagoAsync(
            string userId, int ventaId, string? referenciaExternaProveedor, CancellationToken ct = default);

        /// <summary>Cancela una venta pendiente y devuelve el stock reservado.</summary>
        Task<ResultadoOperacionCheckout> CancelarAsync(
            string userId, int ventaId, string motivo, CancellationToken ct = default);

        /// <summary>
        /// Expira las reservas vencidas devolviendo su stock. La ejecuta el
        /// servicio en segundo plano; devuelve cuántas ventas expiró.
        /// </summary>
        Task<int> ExpirarReservasVencidasAsync(CancellationToken ct = default);
    }
}
