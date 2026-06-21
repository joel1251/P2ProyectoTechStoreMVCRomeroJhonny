using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace TechStoreMVC.Models
{
    public class Garantia : IAuditable, ISoftDeletable
    {
        public int Id { get; set; }

        [Required]
        [StringLength(100)]
        public string Nombre { get; set; } = string.Empty;

        [Range(0, 120)]
        public int Meses { get; set; }

        [StringLength(250)]
        public string? Descripcion { get; set; }

        public bool Activo { get; set; } = true;
        public DateTime FechaCreacion { get; set; } = DateTime.UtcNow;
        public DateTime? FechaActualizacion { get; set; }
        public DateTime? FechaEliminacion { get; set; }

        public ICollection<Producto>? Productos { get; set; }
    }
}
