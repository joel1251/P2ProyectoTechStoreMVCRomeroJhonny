using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace TechStoreMVC.Models
{
    /// <summary>
    /// Intento de pago persistido. Cada pulsación de "Pagar" genera exactamente
    /// una fila, de modo que la venta conserva la traza completa de reintentos,
    /// cancelaciones y aprobaciones.
    ///
    /// Nunca se guardan credenciales, tokens de acceso, números de tarjeta ni
    /// cuerpos crudos de respuesta del proveedor: solo identificadores públicos
    /// de la orden y un resumen saneado.
    /// </summary>
    public class TransaccionPago : IAuditable, ISoftDeletable
    {
        public int Id { get; set; }

        public int VentaId { get; set; }

        [ForeignKey("VentaId")]
        public Venta? Venta { get; set; }

        /// <summary>PayPal | PayPhone | Simulada</summary>
        [Required]
        [StringLength(30)]
        public string Proveedor { get; set; } = string.Empty;

        public EstadoTransaccionPago Estado { get; set; } = EstadoTransaccionPago.Creada;

        [Column(TypeName = "numeric(18,2)")]
        public decimal Monto { get; set; }

        [Required]
        [StringLength(3)]
        public string Moneda { get; set; } = "USD";

        /// <summary>
        /// Identificador de la orden en el proveedor (orderId de PayPal,
        /// transactionId de PayPhone). Es público, no es un secreto.
        /// </summary>
        [StringLength(120)]
        public string? ReferenciaExterna { get; set; }

        /// <summary>
        /// Clave de idempotencia del intento. Impide que un doble clic o un
        /// reenvío del formulario genere dos cobros.
        /// </summary>
        [Required]
        [StringLength(64)]
        public string ClaveIdempotencia { get; set; } = string.Empty;

        /// <summary>Número de intento dentro de la venta (1, 2, 3...).</summary>
        public int NumeroIntento { get; set; } = 1;

        /// <summary>Resumen saneado de la respuesta del proveedor (sin secretos).</summary>
        [StringLength(500)]
        public string? Resultado { get; set; }

        /// <summary>Mensaje de error legible para el usuario, ya saneado.</summary>
        [StringLength(500)]
        public string? MensajeError { get; set; }

        public DateTime? FechaAprobacion { get; set; }

        public bool Activo { get; set; } = true;
        public DateTime FechaCreacion { get; set; } = DateTime.UtcNow;
        public DateTime? FechaActualizacion { get; set; }
        public DateTime? FechaEliminacion { get; set; }
    }
}
