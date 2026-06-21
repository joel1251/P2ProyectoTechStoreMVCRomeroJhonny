using System.ComponentModel.DataAnnotations.Schema;

namespace TechStoreMVC.Models;

public class DetalleVenta : IAuditable, ISoftDeletable
{
    public int Id { get; set; }

    public int Cantidad { get; set; }

    public decimal PrecioUnitario { get; set; }

    public decimal Subtotal { get; set; }

    public bool Activo { get; set; } = true;
    public DateTime FechaCreacion { get; set; } = DateTime.UtcNow;
    public DateTime? FechaActualizacion { get; set; }
    public DateTime? FechaEliminacion { get; set; }

    public int VentaId { get; set; }

    [ForeignKey("VentaId")]
    public Venta? Venta { get; set; }

    public int ProductoId { get; set; }

    [ForeignKey("ProductoId")]
    public Producto? Producto { get; set; }
}