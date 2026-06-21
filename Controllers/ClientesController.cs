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
    public class ClientesController : Controller
    {
        private readonly AppDbContext _context;

        public ClientesController(AppDbContext context)
        {
            _context = context;
        }

        // GET: Clientes  → Todos los roles
        public async Task<IActionResult> Index(string? buscar, int pagina = 1)
        {
            int tamanioPagina = 8;
            var consulta = _context.Clientes.Where(c => c.Activo).AsQueryable();

            if (!string.IsNullOrWhiteSpace(buscar))
                consulta = consulta.Where(c => c.Nombre.Contains(buscar) ||
                    c.Cedula.Contains(buscar) ||
                    (c.Telefono != null && c.Telefono.Contains(buscar)));

            int total = await consulta.CountAsync();
            var clientes = await consulta.OrderBy(c => c.Nombre)
                .Skip((pagina - 1) * tamanioPagina).Take(tamanioPagina).ToListAsync();

            ViewBag.Buscar = buscar;
            ViewBag.PaginaActual = pagina;
            ViewBag.TotalPaginas = (int)Math.Ceiling((double)total / tamanioPagina);
            ViewBag.TotalRegistros = total;
            return View(clientes);
        }

        // GET: Clientes/Details/5  → Todos los roles
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null) return NotFound();
            var cliente = await _context.Clientes.FirstOrDefaultAsync(m => m.Id == id);
            if (cliente == null) return NotFound();
            return View(cliente);
        }

        // GET: Clientes/Create  → Administrador, Vendedor
        [Authorize(Roles = "Administrador,Vendedor")]
        public IActionResult Create()
        {
            return View();
        }

        // POST: Clientes/Create  → Administrador, Vendedor
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Administrador,Vendedor")]
        public async Task<IActionResult> Create([Bind("Id,Nombre,Cedula,Telefono,Activo")] Cliente cliente)
        {
            if (ModelState.IsValid)
            {
                _context.Add(cliente);
                await _context.SaveChangesAsync();
                TempData["Success"] = $"Cliente '{cliente.Nombre}' creado correctamente.";
                return RedirectToAction(nameof(Index));
            }
            return View(cliente);
        }

        // GET: Clientes/Edit/5  → Administrador, Vendedor
        [Authorize(Roles = "Administrador,Vendedor")]
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null) return NotFound();
            var cliente = await _context.Clientes.FindAsync(id);
            if (cliente == null) return NotFound();
            return View(cliente);
        }

        // POST: Clientes/Edit/5  → Administrador, Vendedor
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Administrador,Vendedor")]
        public async Task<IActionResult> Edit(int id, [Bind("Id,Nombre,Cedula,Telefono,Activo")] Cliente cliente)
        {
            if (id != cliente.Id) return NotFound();

            if (ModelState.IsValid)
            {
                try
                {
                    _context.Update(cliente);
                    await _context.SaveChangesAsync();
                    TempData["Success"] = $"Cliente '{cliente.Nombre}' actualizado correctamente.";
                }
                catch (DbUpdateConcurrencyException)
                {
                    if (!ClienteExists(cliente.Id)) return NotFound();
                    else throw;
                }
                return RedirectToAction(nameof(Index));
            }
            return View(cliente);
        }

        // GET: Clientes/Delete/5  → Solo Administrador
        [Authorize(Roles = "Administrador")]
        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null) return NotFound();
            var cliente = await _context.Clientes.FirstOrDefaultAsync(m => m.Id == id);
            if (cliente == null) return NotFound();
            return View(cliente);
        }

        // POST: Clientes/Delete/5  → Solo Administrador
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Administrador")]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var cliente = await _context.Clientes.FindAsync(id);
            if (cliente != null)
            {
                cliente.Activo = false;
                cliente.FechaEliminacion = DateTime.UtcNow;
                _context.Update(cliente);
                await _context.SaveChangesAsync();
                TempData["Success"] = $"Cliente '{cliente.Nombre}' desactivado correctamente.";
            }
            return RedirectToAction(nameof(Index));
        }

        private bool ClienteExists(int id)
        {
            return _context.Clientes.Any(e => e.Id == id);
        }
    }
}
