using System;

namespace TechStoreMVC.ViewModels
{
    public class GenerarDatosMasivosViewModel
    {
        public int TotalCategorias { get; set; }
        public int TotalProductos { get; set; }
        public int TotalClientes { get; set; }
        public int TotalVentas { get; set; }
        public int TotalDetalleVentas { get; set; }
        
        public bool YaPoblada => TotalCategorias > 0 || TotalProductos > 0 || TotalClientes > 0 || TotalVentas > 0 || TotalDetalleVentas > 0;
        
        public DateTime? FechaUltimaGeneracion { get; set; }
        public string? DuracionUltimaGeneracion { get; set; }
    }
}
