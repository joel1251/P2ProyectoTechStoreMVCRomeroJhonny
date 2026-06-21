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
    public class VentasController : Controller
    {
        private readonly AppDbContext _context;
        public VentasController(AppDbContext context) { _context = context; }

        // GET: Ventas  → Todos los roles
        public async Task<IActionResult> Index(string? buscar, int pagina = 1)
        {
            int tam = 8;
            var q = _context.Ventas.Where(v => v.Activo).Include(v => v.Cliente).Include(v => v.MetodoPago).AsQueryable();
            if (!string.IsNullOrWhiteSpace(buscar))
                q = q.Where(v => v.Cliente != null && v.Cliente.Nombre.Contains(buscar));

            int total = await q.CountAsync();
            var lista = await q.OrderByDescending(v => v.FechaVenta)
                .Skip((pagina - 1) * tam).Take(tam).ToListAsync();

            ViewBag.Buscar = buscar; ViewBag.PaginaActual = pagina;
            ViewBag.TotalPaginas = (int)Math.Ceiling((double)total / tam);
            ViewBag.TotalRegistros = total;
            return View(lista);
        }

        // GET: Ventas/Details/5  → Todos los roles
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null) return NotFound();
            var v = await _context.Ventas.Include(x => x.Cliente).Include(x => x.MetodoPago).FirstOrDefaultAsync(m => m.Id == id);
            if (v == null) return NotFound();
            return View(v);
        }

        // GET: Ventas/Create  → Administrador, Vendedor
        [Authorize(Roles = "Administrador,Vendedor")]
        public IActionResult Create()
        {
            ViewData["ClienteId"] = new SelectList(_context.Clientes, "Id", "Nombre");
            ViewData["MetodoPagoId"] = new SelectList(_context.MetodosPago, "Id", "Nombre");
            return View();
        }

        // POST: Ventas/Create  → Administrador, Vendedor
        [HttpPost, ValidateAntiForgeryToken]
        [Authorize(Roles = "Administrador,Vendedor")]
        public async Task<IActionResult> Create([Bind("Id,Total,Activo,ClienteId,MetodoPagoId")] Venta venta)
        {
            if (ModelState.IsValid)
            {
                venta.FechaVenta = DateTime.UtcNow;
                _context.Add(venta);
                await _context.SaveChangesAsync();
                TempData["Success"] = "Venta registrada correctamente.";
                return RedirectToAction(nameof(Index));
            }
            ViewData["ClienteId"] = new SelectList(_context.Clientes, "Id", "Nombre", venta.ClienteId);
            ViewData["MetodoPagoId"] = new SelectList(_context.MetodosPago, "Id", "Nombre", venta.MetodoPagoId);
            return View(venta);
        }

        // GET: Ventas/Edit/5  → Administrador, Vendedor
        [Authorize(Roles = "Administrador,Vendedor")]
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null) return NotFound();
            var v = await _context.Ventas.FindAsync(id);
            if (v == null) return NotFound();
            ViewData["ClienteId"] = new SelectList(_context.Clientes, "Id", "Nombre", v.ClienteId);
            ViewData["MetodoPagoId"] = new SelectList(_context.MetodosPago, "Id", "Nombre", v.MetodoPagoId);
            return View(v);
        }

        // POST: Ventas/Edit/5  → Administrador, Vendedor
        [HttpPost, ValidateAntiForgeryToken]
        [Authorize(Roles = "Administrador,Vendedor")]
        public async Task<IActionResult> Edit(int id, [Bind("Id,FechaVenta,Total,Activo,ClienteId,MetodoPagoId")] Venta venta)
        {
            if (id != venta.Id) return NotFound();
            if (ModelState.IsValid)
            {
                try
                {
                    _context.Update(venta);
                    await _context.SaveChangesAsync();
                    TempData["Success"] = "Venta actualizada correctamente.";
                }
                catch (DbUpdateConcurrencyException)
                {
                    if (!_context.Ventas.Any(e => e.Id == venta.Id)) return NotFound();
                    else throw;
                }
                return RedirectToAction(nameof(Index));
            }
            ViewData["ClienteId"] = new SelectList(_context.Clientes, "Id", "Nombre", venta.ClienteId);
            ViewData["MetodoPagoId"] = new SelectList(_context.MetodosPago, "Id", "Nombre", venta.MetodoPagoId);
            return View(venta);
        }

        // GET: Ventas/Delete/5  → Solo Administrador
        [Authorize(Roles = "Administrador")]
        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null) return NotFound();
            var v = await _context.Ventas.Include(x => x.Cliente).FirstOrDefaultAsync(m => m.Id == id);
            if (v == null) return NotFound();
            return View(v);
        }

        // POST: Ventas/Delete/5  → Solo Administrador
        [HttpPost, ActionName("Delete"), ValidateAntiForgeryToken]
        [Authorize(Roles = "Administrador")]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var v = await _context.Ventas.FindAsync(id);
            if (v != null)
            {
                v.Activo = false;
                v.FechaEliminacion = DateTime.UtcNow;
                _context.Update(v);
                await _context.SaveChangesAsync();
                TempData["Success"] = "Venta desactivada correctamente.";
            }
            return RedirectToAction(nameof(Index));
        }
    }
}
