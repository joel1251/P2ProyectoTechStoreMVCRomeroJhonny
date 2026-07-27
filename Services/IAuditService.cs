using TechStoreMVC.Models;

namespace TechStoreMVC.Services
{
    public interface IAuditService
    {
        /// <summary>
        /// Registra una acción importante. Nunca lanza: un fallo de la bitácora
        /// no debe tumbar la operación de negocio, solo dejar un log de error.
        /// </summary>
        Task RegistrarAsync(
            string accion,
            string resultado = ResultadoAuditoria.Exito,
            string? entidad = null,
            string? entidadId = null,
            string? detalle = null,
            string? usuarioIdExplicito = null,
            string? usuarioNombreExplicito = null);
    }
}
