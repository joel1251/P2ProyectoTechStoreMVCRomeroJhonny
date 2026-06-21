using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace TechStoreMVC.Models
{
    public class MetodoPago : IAuditable, ISoftDeletable
    {
        public int Id { get; set; }

        [Required]
        [StringLength(50)]
        public string Nombre { get; set; } = string.Empty;

        public bool Activo { get; set; } = true;
        public DateTime FechaCreacion { get; set; } = DateTime.UtcNow;
        public DateTime? FechaActualizacion { get; set; }
        public DateTime? FechaEliminacion { get; set; }

        public ICollection<Venta>? Ventas { get; set; }
    }
}
