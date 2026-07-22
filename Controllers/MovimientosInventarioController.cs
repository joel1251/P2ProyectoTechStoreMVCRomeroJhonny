using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using TechStoreMVC.Data;
using TechStoreMVC.Models;

namespace TechStoreMVC.Controllers
{
    [Authorize(Roles = "Administrador,Supervisor,Vendedor")]
    public class MovimientosInventarioController : Controller
    {
        private readonly AppDbContext _context;

        public MovimientosInventarioController(AppDbContext context)
        {
            _context = context;
        }

        // GET: MovimientosInventario
        public async Task<IActionResult> Index(int? productoId, string? tipo, int pagina = 1)
        {
            int tamanioPagina = 20;
            var consulta = _context.MovimientosInventario
                .Include(m => m.Producto)
                .OrderByDescending(m => m.FechaCreacion)
                .AsQueryable();

            if (productoId.HasValue)
            {
                consulta = consulta.Where(m => m.ProductoId == productoId.Value);
            }

            if (!string.IsNullOrEmpty(tipo))
            {
                consulta = consulta.Where(m => m.TipoMovimiento == tipo);
            }

            int total = await consulta.CountAsync();
            var movimientos = await consulta
                .Skip((pagina - 1) * tamanioPagina)
                .Take(tamanioPagina)
                .ToListAsync();

            ViewBag.Productos = await _context.Productos.Where(p => p.Activo).OrderBy(p => p.Nombre).ToListAsync();
            ViewBag.ProductoId = productoId;
            ViewBag.Tipo = tipo;
            ViewBag.PaginaActual = pagina;
            ViewBag.TotalPaginas = (int)Math.Ceiling((double)total / tamanioPagina);

            return View(movimientos);
        }

        // GET: MovimientosInventario/Create
        [Authorize(Roles = "Administrador,Supervisor")]
        public IActionResult Create(int? productoId)
        {
            ViewData["ProductoId"] = new SelectList(_context.Productos.Where(p => p.Activo).OrderBy(p => p.Nombre), "Id", "Nombre", productoId);
            return View();
        }

        // POST: MovimientosInventario/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Administrador,Supervisor")]
        public async Task<IActionResult> Create([Bind("ProductoId,Cantidad,TipoMovimiento,Motivo")] MovimientoInventario movimiento)
        {
            if (ModelState.IsValid)
            {
                // Iniciar transacción atómica para asegurar la integridad
                using var transaction = await _context.Database.BeginTransactionAsync();
                try
                {
                    var producto = await _context.Productos.FindAsync(movimiento.ProductoId);
                    if (producto == null)
                    {
                        ModelState.AddModelError(string.Empty, "Producto no encontrado.");
                    }
                    else
                    {
                        if (movimiento.TipoMovimiento == "Salida" && producto.Stock < movimiento.Cantidad)
                        {
                            ModelState.AddModelError(string.Empty, "Stock insuficiente para realizar esta salida.");
                        }
                        else
                        {
                            movimiento.FechaCreacion = DateTime.UtcNow;
                            movimiento.Activo = true;

                            if (movimiento.TipoMovimiento == "Entrada")
                            {
                                producto.Stock += movimiento.Cantidad;
                            }
                            else if (movimiento.TipoMovimiento == "Salida")
                            {
                                producto.Stock -= movimiento.Cantidad;
                            }

                            _context.Add(movimiento);
                            _context.Update(producto);
                            await _context.SaveChangesAsync();
                            await transaction.CommitAsync();

                            TempData["Success"] = "Movimiento registrado y stock actualizado.";
                            return RedirectToAction(nameof(Index));
                        }
                    }
                }
                catch (Exception)
                {
                    await transaction.RollbackAsync();
                    ModelState.AddModelError(string.Empty, "Ocurrió un error al procesar el movimiento.");
                }
            }
            
            ViewData["ProductoId"] = new SelectList(_context.Productos.Where(p => p.Activo).OrderBy(p => p.Nombre), "Id", "Nombre", movimiento.ProductoId);
            return View(movimiento);
        }
    }
}
