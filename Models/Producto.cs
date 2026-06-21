using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace TechStoreMVC.Models;

public class Producto : IAuditable, ISoftDeletable
{
    public int Id { get; set; }

    [Required]
    [StringLength(100)]
    public string Nombre { get; set; } = string.Empty;

    [Range(0.01, 99999)]
    public decimal Precio { get; set; }

    public int Stock { get; set; }

    public bool Activo { get; set; } = true;

    public DateTime FechaCreacion { get; set; } = DateTime.UtcNow;
    public DateTime? FechaActualizacion { get; set; }
    public DateTime? FechaEliminacion { get; set; }

    public int CategoriaId { get; set; }

    [ForeignKey("CategoriaId")]
    public Categoria? Categoria { get; set; }

    public int ProveedorId { get; set; }

    [ForeignKey("ProveedorId")]
    public Proveedor? Proveedor { get; set; }

    public int? GarantiaId { get; set; }

    [ForeignKey("GarantiaId")]
    public Garantia? Garantia { get; set; }
}