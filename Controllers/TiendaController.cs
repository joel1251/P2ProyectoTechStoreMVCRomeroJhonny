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
    public class TiendaController : Controller
    {
        private readonly AppDbContext _context;

        public TiendaController(AppDbContext context)
        {
            _context = context;
        }

        // GET: /Tienda
        public async Task<IActionResult> Index(string? buscar, int? categoriaId, string? orden, int pagina = 1)
        {
            int tamanioPagina = 12;
            var consulta = _context.Productos
                .Include(p => p.Categoria)
                .Where(p => p.Activo)
                .AsQueryable();

            if (categoriaId.HasValue)
            {
                consulta = consulta.Where(p => p.CategoriaId == categoriaId.Value);
            }

            if (!string.IsNullOrWhiteSpace(buscar))
            {
                consulta = consulta.Where(p => p.Nombre.Contains(buscar) || 
                    (p.Categoria != null && p.Categoria.Nombre.Contains(buscar)));
            }

            consulta = orden switch
            {
                "precio_asc" => consulta.OrderBy(p => p.Precio),
                "precio_desc" => consulta.OrderByDescending(p => p.Precio),
                "nombre_desc" => consulta.OrderByDescending(p => p.Nombre),
                _ => consulta.OrderBy(p => p.Nombre) // "nombre_asc" por defecto
            };

            int total = await consulta.CountAsync();
            var productos = await consulta
                .Skip((pagina - 1) * tamanioPagina)
                .Take(tamanioPagina)
                .ToListAsync();

            ViewBag.Categorias = await _context.Categorias.Where(c => c.Activo).OrderBy(c => c.Nombre).ToListAsync();
            ViewBag.Buscar = buscar;
            ViewBag.CategoriaId = categoriaId;
            ViewBag.Orden = orden;
            ViewBag.PaginaActual = pagina;
            ViewBag.TotalPaginas = (int)Math.Ceiling((double)total / tamanioPagina);
            ViewBag.TotalRegistros = total;

            return View(productos);
        }

        // GET: /Tienda/Details/5
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null) return NotFound();

            var producto = await _context.Productos
                .Include(p => p.Categoria)
                .Include(p => p.Proveedor)
                .Include(p => p.Garantia)
                .FirstOrDefaultAsync(m => m.Id == id && m.Activo);

            if (producto == null) return NotFound();

            return View(producto);
        }
    }
}
