namespace TechStoreMVC.Services
{
    public record RespuestaIa(
        bool Exito,
        string? Texto,
        string? Error,
        bool ServicioNoDisponible = false,
        long MilisegundosRespuesta = 0,
        string? Modelo = null);

    public record EstadoOllama(bool Disponible, string BaseUrl, string Modelo, string Mensaje, IReadOnlyList<string> ModelosInstalados);

    public interface IOllamaService
    {
        /// <summary>Comprueba disponibilidad sin lanzar excepciones.</summary>
        Task<EstadoOllama> ObtenerEstadoAsync(CancellationToken ct = default);

        /// <summary>
        /// Función de negocio: redacta una ficha comercial para un producto del
        /// catálogo, apoyándose en datos reales (categoría, proveedor, precio,
        /// stock, unidades vendidas).
        /// </summary>
        Task<RespuestaIa> GenerarFichaProductoAsync(int productoId, CancellationToken ct = default);

        /// <summary>
        /// Función de negocio: resume las métricas de ventas del período y
        /// sugiere acciones concretas de inventario.
        /// </summary>
        Task<RespuestaIa> ResumirDesempenoComercialAsync(CancellationToken ct = default);

        /// <summary>
        /// Permite enviar cualquier pregunta libre al asistente.
        /// </summary>
        Task<RespuestaIa> ChatLibreAsync(string mensaje, CancellationToken ct = default);
    }
}
