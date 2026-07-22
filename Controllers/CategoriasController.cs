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
    [Authorize(Roles = "Administrador,Supervisor,Vendedor")]
    public class CategoriasController : Controller
    {
        private readonly AppDbContext _context;

        public CategoriasController(AppDbContext context)
        {
            _context = context;
        }

        // GET: Categorias  → Todos los roles
        public async Task<IActionResult> Index(string? buscar, int pagina = 1)
        {
            int tamanioPagina = 8;
            var consulta = _context.Categorias.Where(c => c.Activo).AsQueryable();

            if (!string.IsNullOrWhiteSpace(buscar))
                consulta = consulta.Where(c => c.Nombre.Contains(buscar) || (c.Descripcion != null && c.Descripcion.Contains(buscar)));

            int total = await consulta.CountAsync();

            var categorias = await consulta
                .OrderBy(c => c.Nombre)
                .Skip((pagina - 1) * tamanioPagina)
                .Take(tamanioPagina)
                .ToListAsync();

            ViewBag.Buscar = buscar;
            ViewBag.PaginaActual = pagina;
            ViewBag.TotalPaginas = (int)Math.Ceiling((double)total / tamanioPagina);
            ViewBag.TotalRegistros = total;

            return View(categorias);
        }

        // GET: Categorias/Details/5  → Todos los roles
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null) return NotFound();

            var categoria = await _context.Categorias
                .FirstOrDefaultAsync(m => m.Id == id);
            if (categoria == null) return NotFound();

            return View(categoria);
        }

        // GET: Categorias/Create  → Administrador, Vendedor
        [Authorize(Roles = "Administrador,Vendedor")]
        public IActionResult Create()
        {
            return View();
        }

        // POST: Categorias/Create  → Administrador, Vendedor
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Administrador,Vendedor")]
        public async Task<IActionResult> Create([Bind("Id,Nombre,Descripcion,Activo")] Categoria categoria)
        {
            if (ModelState.IsValid)
            {
                try
                {
                    categoria.FechaCreacion = DateTime.UtcNow;
                    _context.Add(categoria);
                    await _context.SaveChangesAsync();
                    TempData["Success"] = $"Categoría '{categoria.Nombre}' creada correctamente.";
                    return RedirectToAction(nameof(Index));
                }
                catch (Exception ex)
                {
                    TempData["Error"] = "Error al guardar: " + ex.Message;
                }
            }
            return View(categoria);
        }

        // GET: Categorias/Edit/5  → Administrador, Vendedor
        [Authorize(Roles = "Administrador,Vendedor")]
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null) return NotFound();
            var categoria = await _context.Categorias.FindAsync(id);
            if (categoria == null) return NotFound();
            return View(categoria);
        }

        // POST: Categorias/Edit/5  → Administrador, Vendedor
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Administrador,Vendedor")]
        public async Task<IActionResult> Edit(int id, [Bind("Id,Nombre,Descripcion,Activo,FechaCreacion")] Categoria categoria)
        {
            if (id != categoria.Id) return NotFound();

            if (ModelState.IsValid)
            {
                try
                {
                    if (categoria.FechaCreacion.Kind == DateTimeKind.Unspecified)
                        categoria.FechaCreacion = DateTime.SpecifyKind(categoria.FechaCreacion, DateTimeKind.Utc);
                    _context.Update(categoria);
                    await _context.SaveChangesAsync();
                    TempData["Success"] = $"Categoría '{categoria.Nombre}' actualizada correctamente.";
                    return RedirectToAction(nameof(Index));
                }
                catch (DbUpdateConcurrencyException)
                {
                    if (!CategoriaExists(categoria.Id)) return NotFound();
                    else throw;
                }
                catch (Exception ex)
                {
                    TempData["Error"] = "Error al actualizar: " + ex.Message;
                }
            }
            return View(categoria);
        }

        // GET: Categorias/Delete/5  → Solo Administrador
        [Authorize(Roles = "Administrador")]
        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null) return NotFound();
            var categoria = await _context.Categorias.FirstOrDefaultAsync(m => m.Id == id);
            if (categoria == null) return NotFound();
            return View(categoria);
        }

        // POST: Categorias/Delete/5  → Solo Administrador
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Administrador")]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            try
            {
                var categoria = await _context.Categorias.FindAsync(id);
                if (categoria != null)
                {
                    categoria.Activo = false;
                    categoria.FechaEliminacion = DateTime.UtcNow;
                    _context.Update(categoria);
                    await _context.SaveChangesAsync();
                    TempData["Success"] = $"Categoría '{categoria.Nombre}' desactivada correctamente.";
                }
            }
            catch (Exception ex)
            {
                TempData["Error"] = "No se pudo desactivar: " + ex.Message;
            }
            return RedirectToAction(nameof(Index));
        }

        private bool CategoriaExists(int id)
        {
            return _context.Categorias.Any(e => e.Id == id);
        }
    }
}
