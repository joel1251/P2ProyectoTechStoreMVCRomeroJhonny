using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace TechStoreMVC.Models;

public class Venta : IAuditable, ISoftDeletable
{
    public int Id { get; set; }

    public DateTime FechaVenta { get; set; } = DateTime.UtcNow;

    public decimal Total { get; set; }

    public bool Activo { get; set; } = true;

    public DateTime FechaCreacion { get; set; } = DateTime.UtcNow;
    public DateTime? FechaActualizacion { get; set; }
    public DateTime? FechaEliminacion { get; set; }

    // ── Ciclo de vida del pago ────────────────────────────────────────────

    /// <summary>
    /// Estado del pedido. Una venta solo cuenta como ingreso cuando llega a
    /// <see cref="EstadoVenta.Pagada"/>; mientras esté
    /// <see cref="EstadoVenta.Pendiente"/> mantiene stock reservado.
    /// </summary>
    public EstadoVenta Estado { get; set; } = EstadoVenta.Pendiente;

    /// <summary>
    /// Clave de idempotencia del pedido, emitida en el GET del checkout. El
    /// índice único sobre esta columna es lo que hace imposible que un doble
    /// envío del formulario cree dos ventas.
    /// </summary>
    [StringLength(64)]
    public string? ClaveIdempotencia { get; set; }

    /// <summary>Instante en que caduca la reserva de stock de una venta pendiente.</summary>
    public DateTime? FechaExpiracionReserva { get; set; }

    /// <summary>Momento en que el proveedor confirmó el cobro.</summary>
    public DateTime? FechaPago { get; set; }

    /// <summary>Monto realmente capturado por el proveedor.</summary>
    public decimal MontoPagado { get; set; }

    /// <summary>Proveedor que finalmente cobró: PayPal | PayPhone | Simulada.</summary>
    [StringLength(30)]
    public string? ProveedorPago { get; set; }

    /// <summary>Motivo de cancelación / fallo, saneado para mostrar al usuario.</summary>
    [StringLength(300)]
    public string? MotivoEstado { get; set; }

    /// <summary>Indica si el stock reservado ya fue devuelto al inventario.</summary>
    public bool StockLiberado { get; set; }

    // ── Relaciones ────────────────────────────────────────────────────────

    public int ClienteId { get; set; }

    [ForeignKey("ClienteId")]
    public Cliente? Cliente { get; set; }

    public int? MetodoPagoId { get; set; }

    [ForeignKey("MetodoPagoId")]
    public MetodoPago? MetodoPago { get; set; }

    public ICollection<DetalleVenta>? Detalles { get; set; }

    public ICollection<TransaccionPago>? Transacciones { get; set; }
}
