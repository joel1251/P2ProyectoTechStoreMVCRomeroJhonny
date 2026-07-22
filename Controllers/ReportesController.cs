using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TechStoreMVC.Services;

namespace TechStoreMVC.Controllers
{
    [Authorize(Roles = "Administrador,Vendedor")]
    public class ReportesController : Controller
    {
        private readonly IReporteService _reporteService;

        public ReportesController(IReporteService reporteService)
        {
            _reporteService = reporteService;
        }

        public async Task<IActionResult> Index()
        {
            try
            {
                ViewBag.TotalVentas = await _reporteService.GetTotalVentasAsync();
                ViewBag.PromedioVenta = await _reporteService.GetPromedioVentaAsync();
                ViewBag.TotalProductos = await _reporteService.GetTotalProductosAsync();
                ViewBag.TotalClientes = await _reporteService.GetTotalClientesAsync();

                ViewBag.TopClientes = await _reporteService.GetTopClientesAsync(5);
                ViewBag.TopProductos = await _reporteService.GetTopProductosAsync(5);
                ViewBag.VentasPorMes = await _reporteService.GetVentasPorMesAsync();
            }
            catch (Exception ex)
            {
                TempData["Error"] = "Error al generar reportes: " + ex.Message;
                ViewBag.TotalVentas = 0m;
                ViewBag.PromedioVenta = 0m;
                ViewBag.TotalProductos = 0;
                ViewBag.TotalClientes = 0;
                ViewBag.TopClientes = new System.Collections.Generic.List<TopClienteReporte>();
                ViewBag.TopProductos = new System.Collections.Generic.List<TopProductoReporte>();
                ViewBag.VentasPorMes = new System.Collections.Generic.List<VentasMensualesReporte>();
            }

            return View();
        }

        public async Task<IActionResult> ExportarCsv()
        {
            var topProductos = await _reporteService.GetTopProductosAsync(10);
            
            var builder = new System.Text.StringBuilder();
            builder.AppendLine("Producto,Cantidad Vendida,Total Recaudado");
            
            foreach (var prod in topProductos)
            {
                builder.AppendLine($"{prod.Producto},{prod.CantidadVendida},{prod.TotalRecaudado}");
            }
            
            var data = System.Text.Encoding.UTF8.GetBytes(builder.ToString());
            return File(data, "text/csv", $"ReporteProductos_{DateTime.Now:yyyyMMdd_HHmm}.csv");
        }
    }
}
