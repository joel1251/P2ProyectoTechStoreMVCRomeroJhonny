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
    public class ProductosController : Controller
    {
        private readonly AppDbContext _context;

        public ProductosController(AppDbContext context)
        {
            _context = context;
        }

        // GET: Productos  → Todos los roles
        public async Task<IActionResult> Index(string? buscar, int pagina = 1)
        {
            int tamanioPagina = 8;
            var consulta = _context.Productos
                .Where(p => p.Activo)
                .Include(p => p.Categoria)
                .Include(p => p.Proveedor)
                .Include(p => p.Garantia)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(buscar))
                consulta = consulta.Where(p => p.Nombre.Contains(buscar) ||
                    (p.Categoria != null && p.Categoria.Nombre.Contains(buscar)) ||
                    (p.Proveedor != null && p.Proveedor.Nombre.Contains(buscar)));

            int total = await consulta.CountAsync();
            var productos = await consulta
                .OrderBy(p => p.Nombre)
                .Skip((pagina - 1) * tamanioPagina)
                .Take(tamanioPagina)
                .ToListAsync();

            ViewBag.Buscar = buscar;
            ViewBag.PaginaActual = pagina;
            ViewBag.TotalPaginas = (int)Math.Ceiling((double)total / tamanioPagina);
            ViewBag.TotalRegistros = total;

            return View(productos);
        }

        // GET: Productos/Details/5  → Todos los roles
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null) return NotFound();
            var producto = await _context.Productos
                .Include(p => p.Categoria)
                .Include(p => p.Proveedor)
                .Include(p => p.Garantia)
                .FirstOrDefaultAsync(m => m.Id == id);
            if (producto == null) return NotFound();
            return View(producto);
        }

        // GET: Productos/Create  → Administrador, Vendedor
        [Authorize(Roles = "Administrador,Vendedor")]
        public IActionResult Create()
        {
            ViewData["CategoriaId"] = new SelectList(_context.Categorias, "Id", "Nombre");
            ViewData["ProveedorId"] = new SelectList(_context.Proveedores, "Id", "Nombre");
            ViewData["GarantiaId"]  = new SelectList(_context.Garantias, "Id", "Nombre");
            return View();
        }

        // POST: Productos/Create  → Administrador, Vendedor
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Administrador,Vendedor")]
        public async Task<IActionResult> Create([Bind("Id,Nombre,Precio,Stock,Activo,CategoriaId,ProveedorId,GarantiaId")] Producto producto)
        {
            if (ModelState.IsValid)
            {
                _context.Add(producto);
                await _context.SaveChangesAsync();
                TempData["Success"] = $"Producto '{producto.Nombre}' creado correctamente.";
                return RedirectToAction(nameof(Index));
            }
            ViewData["CategoriaId"] = new SelectList(_context.Categorias, "Id", "Nombre", producto.CategoriaId);
            ViewData["ProveedorId"] = new SelectList(_context.Proveedores, "Id", "Nombre", producto.ProveedorId);
            ViewData["GarantiaId"]  = new SelectList(_context.Garantias, "Id", "Nombre", producto.GarantiaId);
            return View(producto);
        }

        // GET: Productos/Edit/5  → Administrador, Vendedor
        [Authorize(Roles = "Administrador,Vendedor")]
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null) return NotFound();
            var producto = await _context.Productos.FindAsync(id);
            if (producto == null) return NotFound();
            ViewData["CategoriaId"] = new SelectList(_context.Categorias, "Id", "Nombre", producto.CategoriaId);
            ViewData["ProveedorId"] = new SelectList(_context.Proveedores, "Id", "Nombre", producto.ProveedorId);
            ViewData["GarantiaId"]  = new SelectList(_context.Garantias, "Id", "Nombre", producto.GarantiaId);
            return View(producto);
        }

        // POST: Productos/Edit/5  → Administrador, Vendedor
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Administrador,Vendedor")]
        public async Task<IActionResult> Edit(int id, [Bind("Id,Nombre,Precio,Stock,Activo,CategoriaId,ProveedorId,GarantiaId")] Producto producto)
        {
            if (id != producto.Id) return NotFound();

            if (ModelState.IsValid)
            {
                try
                {
                    _context.Update(producto);
                    await _context.SaveChangesAsync();
                    TempData["Success"] = $"Producto '{producto.Nombre}' actualizado correctamente.";
                }
                catch (DbUpdateConcurrencyException)
                {
                    if (!ProductoExists(producto.Id)) return NotFound();
                    else throw;
                }
                return RedirectToAction(nameof(Index));
            }
            ViewData["CategoriaId"] = new SelectList(_context.Categorias, "Id", "Nombre", producto.CategoriaId);
            ViewData["ProveedorId"] = new SelectList(_context.Proveedores, "Id", "Nombre", producto.ProveedorId);
            ViewData["GarantiaId"]  = new SelectList(_context.Garantias, "Id", "Nombre", producto.GarantiaId);
            return View(producto);
        }

        // GET: Productos/Delete/5  → Solo Administrador
        [Authorize(Roles = "Administrador")]
        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null) return NotFound();
            var producto = await _context.Productos
                .Include(p => p.Categoria)
                .Include(p => p.Proveedor)
                .FirstOrDefaultAsync(m => m.Id == id);
            if (producto == null) return NotFound();
            return View(producto);
        }

        // POST: Productos/Delete/5  → Solo Administrador
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Administrador")]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var producto = await _context.Productos.FindAsync(id);
            if (producto != null)
            {
                producto.Activo = false;
                producto.FechaEliminacion = DateTime.UtcNow;
                _context.Update(producto);
                await _context.SaveChangesAsync();
                TempData["Success"] = $"Producto '{producto.Nombre}' desactivado correctamente.";
            }
            return RedirectToAction(nameof(Index));
        }

        private bool ProductoExists(int id)
        {
            return _context.Productos.Any(e => e.Id == id);
        }
    }
}
