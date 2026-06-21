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
    [Authorize(Roles = "Administrador,Vendedor")]
    public class DetalleVentasController : Controller
    {
        private readonly AppDbContext _context;
        public DetalleVentasController(AppDbContext context) { _context = context; }

        // GET: DetalleVentas  → Todos los roles
        public async Task<IActionResult> Index(string? buscar, int pagina = 1)
        {
            int tam = 8;
            var q = _context.DetalleVentas.Where(d => d.Activo)
                .Include(d => d.Venta).ThenInclude(v => v!.Cliente)
                .Include(d => d.Producto)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(buscar))
                q = q.Where(d => d.Producto != null && d.Producto.Nombre.Contains(buscar));

            int total = await q.CountAsync();
            var lista = await q.OrderByDescending(d => d.Id)
                .Skip((pagina - 1) * tam).Take(tam).ToListAsync();

            ViewBag.Buscar = buscar; ViewBag.PaginaActual = pagina;
            ViewBag.TotalPaginas = (int)Math.Ceiling((double)total / tam);
            ViewBag.TotalRegistros = total;
            return View(lista);
        }

        // GET: DetalleVentas/Details/5  → Todos los roles
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null) return NotFound();
            var d = await _context.DetalleVentas
                .Include(x => x.Venta).Include(x => x.Producto)
                .FirstOrDefaultAsync(m => m.Id == id);
            if (d == null) return NotFound();
            return View(d);
        }

        // GET: DetalleVentas/Create  → Administrador, Vendedor
        [Authorize(Roles = "Administrador,Vendedor")]
        public IActionResult Create()
        {
            ViewData["VentaId"]    = new SelectList(_context.Ventas,    "Id", "Id");
            ViewData["ProductoId"] = new SelectList(_context.Productos, "Id", "Nombre");
            return View();
        }

        // POST: DetalleVentas/Create  → Administrador, Vendedor
        [HttpPost, ValidateAntiForgeryToken]
        [Authorize(Roles = "Administrador,Vendedor")]
        public async Task<IActionResult> Create([Bind("Id,Cantidad,PrecioUnitario,Subtotal,VentaId,ProductoId")] DetalleVenta detalle)
        {
            if (ModelState.IsValid)
            {
                _context.Add(detalle);
                await _context.SaveChangesAsync();
                TempData["Success"] = "Detalle de venta creado correctamente.";
                return RedirectToAction(nameof(Index));
            }
            ViewData["VentaId"]    = new SelectList(_context.Ventas,    "Id", "Id",      detalle.VentaId);
            ViewData["ProductoId"] = new SelectList(_context.Productos, "Id", "Nombre",  detalle.ProductoId);
            return View(detalle);
        }

        // GET: DetalleVentas/Edit/5  → Administrador, Vendedor
        [Authorize(Roles = "Administrador,Vendedor")]
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null) return NotFound();
            var d = await _context.DetalleVentas.FindAsync(id);
            if (d == null) return NotFound();
            ViewData["VentaId"]    = new SelectList(_context.Ventas,    "Id", "Id",     d.VentaId);
            ViewData["ProductoId"] = new SelectList(_context.Productos, "Id", "Nombre", d.ProductoId);
            return View(d);
        }

        // POST: DetalleVentas/Edit/5  → Administrador, Vendedor
        [HttpPost, ValidateAntiForgeryToken]
        [Authorize(Roles = "Administrador,Vendedor")]
        public async Task<IActionResult> Edit(int id, [Bind("Id,Cantidad,PrecioUnitario,Subtotal,VentaId,ProductoId")] DetalleVenta detalle)
        {
            if (id != detalle.Id) return NotFound();
            if (ModelState.IsValid)
            {
                try
                {
                    _context.Update(detalle);
                    await _context.SaveChangesAsync();
                    TempData["Success"] = "Detalle actualizado correctamente.";
                }
                catch (DbUpdateConcurrencyException)
                {
                    if (!_context.DetalleVentas.Any(e => e.Id == detalle.Id)) return NotFound();
                    else throw;
                }
                return RedirectToAction(nameof(Index));
            }
            ViewData["VentaId"]    = new SelectList(_context.Ventas,    "Id", "Id",     detalle.VentaId);
            ViewData["ProductoId"] = new SelectList(_context.Productos, "Id", "Nombre", detalle.ProductoId);
            return View(detalle);
        }

        // GET: DetalleVentas/Delete/5  → Solo Administrador
        [Authorize(Roles = "Administrador")]
        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null) return NotFound();
            var d = await _context.DetalleVentas
                .Include(x => x.Venta).Include(x => x.Producto)
                .FirstOrDefaultAsync(m => m.Id == id);
            if (d == null) return NotFound();
            return View(d);
        }

        // POST: DetalleVentas/Delete/5  → Solo Administrador
        [HttpPost, ActionName("Delete"), ValidateAntiForgeryToken]
        [Authorize(Roles = "Administrador")]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var d = await _context.DetalleVentas.FindAsync(id);
            if (d != null)
            {
                d.Activo = false;
                d.FechaEliminacion = DateTime.UtcNow;
                _context.Update(d);
                await _context.SaveChangesAsync();
                TempData["Success"] = "Detalle de venta desactivado correctamente.";
            }
            return RedirectToAction(nameof(Index));
        }
    }
}
