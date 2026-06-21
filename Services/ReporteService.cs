using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using TechStoreMVC.Data;

namespace TechStoreMVC.Services
{
    public class ReporteService : IReporteService
    {
        private readonly AppDbContext _context;

        public ReporteService(AppDbContext context)
        {
            _context = context;
        }

        public async Task<decimal> GetTotalVentasAsync()
        {
            return await _context.Ventas.SumAsync(v => v.Total);
        }

        public async Task<decimal> GetPromedioVentaAsync()
        {
            return await _context.Ventas.AnyAsync()
                ? await _context.Ventas.AverageAsync(v => v.Total)
                : 0m;
        }

        public async Task<int> GetTotalProductosAsync()
        {
            return await _context.Productos.CountAsync();
        }

        public async Task<int> GetTotalClientesAsync()
        {
            return await _context.Clientes.CountAsync();
        }

        public async Task<List<TopClienteReporte>> GetTopClientesAsync(int count = 5)
        {
            return await _context.Ventas
                .GroupBy(v => v.Cliente!.Nombre)
                .Select(g => new TopClienteReporte
                {
                    Cliente = g.Key,
                    VentasCount = g.Count(),
                    TotalGasto = g.Sum(x => x.Total)
                })
                .OrderByDescending(x => x.TotalGasto)
                .Take(count)
                .ToListAsync();
        }

        public async Task<List<TopProductoReporte>> GetTopProductosAsync(int count = 5)
        {
            return await _context.DetalleVentas
                .GroupBy(d => d.Producto!.Nombre)
                .Select(g => new TopProductoReporte
                {
                    Producto = g.Key,
                    CantidadVendida = g.Sum(x => x.Cantidad),
                    TotalRecaudado = g.Sum(x => x.Subtotal)
                })
                .OrderByDescending(x => x.CantidadVendida)
                .Take(count)
                .ToListAsync();
        }

        public async Task<List<VentasMensualesReporte>> GetVentasPorMesAsync()
        {
            var rawGrouped = await _context.Ventas
                .GroupBy(v => new { v.FechaVenta.Year, v.FechaVenta.Month })
                .Select(g => new
                {
                    g.Key.Year,
                    g.Key.Month,
                    VentasCount = g.Count(),
                    TotalRecaudado = g.Sum(x => x.Total)
                })
                .OrderByDescending(x => x.Year)
                .ThenByDescending(x => x.Month)
                .Take(12)
                .ToListAsync();

            return rawGrouped.Select(x => new VentasMensualesReporte
            {
                Mes = $"{x.Month:D2}/{x.Year}",
                VentasCount = x.VentasCount,
                TotalRecaudado = x.TotalRecaudado
            })
            .ToList();
        }
    }
}
