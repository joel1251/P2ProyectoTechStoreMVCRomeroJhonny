using System.Collections.Generic;
using System.Threading.Tasks;

namespace TechStoreMVC.Services
{
    public interface IReporteService
    {
        Task<decimal> GetTotalVentasAsync();
        Task<decimal> GetPromedioVentaAsync();
        Task<int> GetTotalProductosAsync();
        Task<int> GetTotalClientesAsync();
        
        Task<List<TopClienteReporte>> GetTopClientesAsync(int count = 5);
        Task<List<TopProductoReporte>> GetTopProductosAsync(int count = 5);
        Task<List<VentasMensualesReporte>> GetVentasPorMesAsync();
    }

    public class TopClienteReporte
    {
        public string Cliente { get; set; } = string.Empty;
        public int VentasCount { get; set; }
        public decimal TotalGasto { get; set; }
    }

    public class TopProductoReporte
    {
        public string Producto { get; set; } = string.Empty;
        public int CantidadVendida { get; set; }
        public decimal TotalRecaudado { get; set; }
    }

    public class VentasMensualesReporte
    {
        public string Mes { get; set; } = string.Empty;
        public int VentasCount { get; set; }
        public decimal TotalRecaudado { get; set; }
    }
}
