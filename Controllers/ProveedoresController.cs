using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TechStoreMVC.Data;
using TechStoreMVC.Models;

namespace TechStoreMVC.Controllers
{
    [Authorize(Roles = "Administrador,Vendedor")]
    public class ProveedoresController : Controller
    {
        private readonly AppDbContext _context;
        public ProveedoresController(AppDbContext context) { _context = context; }

        // GET: Proveedores  → Todos los roles
        public async Task<IActionResult> Index(string? buscar, int pagina = 1)
        {
            int tam = 8;
            var q = _context.Proveedores.Where(p => p.Activo).AsQueryable();
            if (!string.IsNullOrWhiteSpace(buscar))
                q = q.Where(p => p.Nombre.Contains(buscar) ||
                    (p.Email != null && p.Email.Contains(buscar)) ||
                    (p.Telefono != null && p.Telefono.Contains(buscar)));

            int total = await q.CountAsync();
            var lista = await q.OrderBy(p => p.Nombre)
                .Skip((pagina - 1) * tam).Take(tam).ToListAsync();

            ViewBag.Buscar = buscar; ViewBag.PaginaActual = pagina;
            ViewBag.TotalPaginas = (int)Math.Ceiling((double)total / tam);
            ViewBag.TotalRegistros = total;
            return View(lista);
        }

        // GET: Proveedores/Details/5  → Todos los roles
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null) return NotFound();
            var p = await _context.Proveedores.FirstOrDefaultAsync(m => m.Id == id);
            if (p == null) return NotFound();
            return View(p);
        }

        // GET: Proveedores/Create  → Administrador, Vendedor
        [Authorize(Roles = "Administrador,Vendedor")]
        public IActionResult Create() => View();

        // POST: Proveedores/Create  → Administrador, Vendedor
        [HttpPost, ValidateAntiForgeryToken]
        [Authorize(Roles = "Administrador,Vendedor")]
        public async Task<IActionResult> Create([Bind("Id,Nombre,Telefono,Email,Activo")] Proveedor proveedor)
        {
            if (ModelState.IsValid)
            {
                _context.Add(proveedor);
                await _context.SaveChangesAsync();
                TempData["Success"] = $"Proveedor '{proveedor.Nombre}' creado correctamente.";
                return RedirectToAction(nameof(Index));
            }
            return View(proveedor);
        }

        // GET: Proveedores/Edit/5  → Administrador, Vendedor
        [Authorize(Roles = "Administrador,Vendedor")]
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null) return NotFound();
            var p = await _context.Proveedores.FindAsync(id);
            if (p == null) return NotFound();
            return View(p);
        }

        // POST: Proveedores/Edit/5  → Administrador, Vendedor
        [HttpPost, ValidateAntiForgeryToken]
        [Authorize(Roles = "Administrador,Vendedor")]
        public async Task<IActionResult> Edit(int id, [Bind("Id,Nombre,Telefono,Email,Activo")] Proveedor proveedor)
        {
            if (id != proveedor.Id) return NotFound();
            if (ModelState.IsValid)
            {
                try
                {
                    _context.Update(proveedor);
                    await _context.SaveChangesAsync();
                    TempData["Success"] = $"Proveedor '{proveedor.Nombre}' actualizado correctamente.";
                }
                catch (DbUpdateConcurrencyException)
                {
                    if (!_context.Proveedores.Any(e => e.Id == proveedor.Id)) return NotFound();
                    else throw;
                }
                return RedirectToAction(nameof(Index));
            }
            return View(proveedor);
        }

        // GET: Proveedores/Delete/5  → Solo Administrador
        [Authorize(Roles = "Administrador")]
        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null) return NotFound();
            var p = await _context.Proveedores.FirstOrDefaultAsync(m => m.Id == id);
            if (p == null) return NotFound();
            return View(p);
        }

        // POST: Proveedores/Delete/5  → Solo Administrador
        [HttpPost, ActionName("Delete"), ValidateAntiForgeryToken]
        [Authorize(Roles = "Administrador")]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var p = await _context.Proveedores.FindAsync(id);
            if (p != null)
            {
                p.Activo = false;
                p.FechaEliminacion = DateTime.UtcNow;
                _context.Update(p);
                await _context.SaveChangesAsync();
                TempData["Success"] = $"Proveedor '{p.Nombre}' desactivado correctamente.";
            }
            return RedirectToAction(nameof(Index));
        }
    }
}
