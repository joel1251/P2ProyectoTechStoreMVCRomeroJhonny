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
    public class MetodosPagoController : Controller
    {
        private readonly AppDbContext _context;

        public MetodosPagoController(AppDbContext context)
        {
            _context = context;
        }

        // GET: MetodosPago
        public async Task<IActionResult> Index(string? buscar, int pagina = 1)
        {
            int tamanioPagina = 8;
            var consulta = _context.MetodosPago.Where(m => m.Activo).AsQueryable();

            if (!string.IsNullOrWhiteSpace(buscar))
                consulta = consulta.Where(m => m.Nombre.Contains(buscar));

            int total = await consulta.CountAsync();

            var lista = await consulta
                .OrderBy(m => m.Nombre)
                .Skip((pagina - 1) * tamanioPagina)
                .Take(tamanioPagina)
                .ToListAsync();

            ViewBag.Buscar = buscar;
            ViewBag.PaginaActual = pagina;
            ViewBag.TotalPaginas = (int)Math.Ceiling((double)total / tamanioPagina);
            ViewBag.TotalRegistros = total;

            return View(lista);
        }

        // GET: MetodosPago/Details/5
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null) return NotFound();

            var metodoPago = await _context.MetodosPago
                .FirstOrDefaultAsync(m => m.Id == id);
            if (metodoPago == null) return NotFound();

            return View(metodoPago);
        }

        // GET: MetodosPago/Create
        [Authorize(Roles = "Administrador,Vendedor")]
        public IActionResult Create()
        {
            return View();
        }

        // POST: MetodosPago/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Administrador,Vendedor")]
        public async Task<IActionResult> Create([Bind("Id,Nombre,Activo")] MetodoPago metodoPago)
        {
            if (ModelState.IsValid)
            {
                _context.Add(metodoPago);
                await _context.SaveChangesAsync();
                TempData["Success"] = $"Método de pago '{metodoPago.Nombre}' creado correctamente.";
                return RedirectToAction(nameof(Index));
            }
            return View(metodoPago);
        }

        // GET: MetodosPago/Edit/5
        [Authorize(Roles = "Administrador,Vendedor")]
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null) return NotFound();

            var metodoPago = await _context.MetodosPago.FindAsync(id);
            if (metodoPago == null) return NotFound();
            return View(metodoPago);
        }

        // POST: MetodosPago/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Administrador,Vendedor")]
        public async Task<IActionResult> Edit(int id, [Bind("Id,Nombre,Activo,FechaCreacion")] MetodoPago metodoPago)
        {
            if (id != metodoPago.Id) return NotFound();

            if (ModelState.IsValid)
            {
                try
                {
                    _context.Update(metodoPago);
                    await _context.SaveChangesAsync();
                    TempData["Success"] = $"Método de pago '{metodoPago.Nombre}' actualizado correctamente.";
                    return RedirectToAction(nameof(Index));
                }
                catch (DbUpdateConcurrencyException)
                {
                    if (!MetodoPagoExists(metodoPago.Id)) return NotFound();
                    else throw;
                }
            }
            return View(metodoPago);
        }

        // GET: MetodosPago/Delete/5
        [Authorize(Roles = "Administrador")]
        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null) return NotFound();

            var metodoPago = await _context.MetodosPago.FirstOrDefaultAsync(m => m.Id == id);
            if (metodoPago == null) return NotFound();

            return View(metodoPago);
        }

        // POST: MetodosPago/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Administrador")]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var metodoPago = await _context.MetodosPago.FindAsync(id);
            if (metodoPago != null)
            {
                metodoPago.Activo = false;
                metodoPago.FechaEliminacion = DateTime.UtcNow;
                _context.Update(metodoPago);
                await _context.SaveChangesAsync();
                TempData["Success"] = $"Método de pago '{metodoPago.Nombre}' desactivado correctamente.";
            }
            return RedirectToAction(nameof(Index));
        }

        private bool MetodoPagoExists(int id)
        {
            return _context.MetodosPago.Any(e => e.Id == id);
        }
    }
}
