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
    [Authorize]
    public class GarantiasController : Controller
    {
        private readonly AppDbContext _context;

        public GarantiasController(AppDbContext context)
        {
            _context = context;
        }

        // GET: Garantias
        public async Task<IActionResult> Index(string? buscar, int pagina = 1)
        {
            int tamanioPagina = 8;
            var consulta = _context.Garantias.Where(g => g.Activo).AsQueryable();

            if (!string.IsNullOrWhiteSpace(buscar))
                consulta = consulta.Where(g => g.Nombre.Contains(buscar) || (g.Descripcion != null && g.Descripcion.Contains(buscar)));

            int total = await consulta.CountAsync();

            var lista = await consulta
                .OrderBy(g => g.Nombre)
                .Skip((pagina - 1) * tamanioPagina)
                .Take(tamanioPagina)
                .ToListAsync();

            ViewBag.Buscar = buscar;
            ViewBag.PaginaActual = pagina;
            ViewBag.TotalPaginas = (int)Math.Ceiling((double)total / tamanioPagina);
            ViewBag.TotalRegistros = total;

            return View(lista);
        }

        // GET: Garantias/Details/5
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null) return NotFound();

            var garantia = await _context.Garantias
                .FirstOrDefaultAsync(m => m.Id == id);
            if (garantia == null) return NotFound();

            return View(garantia);
        }

        // GET: Garantias/Create
        [Authorize(Roles = "Administrador,Vendedor")]
        public IActionResult Create()
        {
            return View();
        }

        // POST: Garantias/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Administrador,Vendedor")]
        public async Task<IActionResult> Create([Bind("Id,Nombre,Meses,Descripcion,Activo")] Garantia garantia)
        {
            if (ModelState.IsValid)
            {
                _context.Add(garantia);
                await _context.SaveChangesAsync();
                TempData["Success"] = $"Garantía '{garantia.Nombre}' creada correctamente.";
                return RedirectToAction(nameof(Index));
            }
            return View(garantia);
        }

        // GET: Garantias/Edit/5
        [Authorize(Roles = "Administrador,Vendedor")]
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null) return NotFound();

            var garantia = await _context.Garantias.FindAsync(id);
            if (garantia == null) return NotFound();
            return View(garantia);
        }

        // POST: Garantias/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Administrador,Vendedor")]
        public async Task<IActionResult> Edit(int id, [Bind("Id,Nombre,Meses,Descripcion,Activo,FechaCreacion")] Garantia garantia)
        {
            if (id != garantia.Id) return NotFound();

            if (ModelState.IsValid)
            {
                try
                {
                    _context.Update(garantia);
                    await _context.SaveChangesAsync();
                    TempData["Success"] = $"Garantía '{garantia.Nombre}' actualizada correctamente.";
                    return RedirectToAction(nameof(Index));
                }
                catch (DbUpdateConcurrencyException)
                {
                    if (!GarantiaExists(garantia.Id)) return NotFound();
                    else throw;
                }
            }
            return View(garantia);
        }

        // GET: Garantias/Delete/5
        [Authorize(Roles = "Administrador")]
        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null) return NotFound();

            var garantia = await _context.Garantias.FirstOrDefaultAsync(m => m.Id == id);
            if (garantia == null) return NotFound();

            return View(garantia);
        }

        // POST: Garantias/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Administrador")]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var garantia = await _context.Garantias.FindAsync(id);
            if (garantia != null)
            {
                garantia.Activo = false;
                garantia.FechaEliminacion = DateTime.UtcNow;
                _context.Update(garantia);
                await _context.SaveChangesAsync();
                TempData["Success"] = $"Garantía '{garantia.Nombre}' desactivada correctamente.";
            }
            return RedirectToAction(nameof(Index));
        }

        private bool GarantiaExists(int id)
        {
            return _context.Garantias.Any(e => e.Id == id);
        }
    }
}
