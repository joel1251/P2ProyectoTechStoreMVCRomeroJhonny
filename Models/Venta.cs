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

    public int ClienteId { get; set; }

    [ForeignKey("ClienteId")]
    public Cliente? Cliente { get; set; }

    public int? MetodoPagoId { get; set; }

    [ForeignKey("MetodoPagoId")]
    public MetodoPago? MetodoPago { get; set; }

    public ICollection<DetalleVenta>? Detalles { get; set; }
}