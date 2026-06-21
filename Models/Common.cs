using System;

namespace TechStoreMVC.Models
{
    public interface IAuditable
    {
        DateTime FechaCreacion { get; set; }
        DateTime? FechaActualizacion { get; set; }
    }

    public interface ISoftDeletable
    {
        bool Activo { get; set; }
        DateTime? FechaEliminacion { get; set; }
    }
}
