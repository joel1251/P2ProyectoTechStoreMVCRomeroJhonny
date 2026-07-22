using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace TechStoreMVC.Models
{
    public class MovimientoInventario : IAuditable, ISoftDeletable
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public int ProductoId { get; set; }
        [ForeignKey("ProductoId")]
        public Producto? Producto { get; set; }

        [Required]
        public int Cantidad { get; set; }

        [Required]
        [StringLength(50)]
        public string TipoMovimiento { get; set; } = string.Empty; // "Entrada" o "Salida"

        [StringLength(200)]
        public string Motivo { get; set; } = string.Empty; // "Compra a proveedor", "Venta a cliente", "Ajuste"

        public int? ReferenciaId { get; set; } // ID de la venta o compra si aplica

        public DateTime FechaCreacion { get; set; }
        public DateTime? FechaActualizacion { get; set; }

        public bool Activo { get; set; } = true;
        public DateTime? FechaEliminacion { get; set; }
    }
}
