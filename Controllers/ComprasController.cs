using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TechStoreMVC.Data;
using TechStoreMVC.Models;

namespace TechStoreMVC.Controllers
{
    [Authorize]
    public class ComprasController : Controller
    {
        private readonly AppDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;

        public ComprasController(AppDbContext context, UserManager<ApplicationUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        // GET: /Compras
        public async Task<IActionResult> Index()
        {
            var userId = _userManager.GetUserId(User);
            var cliente = await _context.Clientes
                .FirstOrDefaultAsync(c => c.ApplicationUserId == userId && c.Activo);

            if (cliente == null)
            {
                // Si no existe el perfil de cliente, no hay compras registradas aún
                return View(new System.Collections.Generic.List<Venta>());
            }

            var compras = await _context.Ventas
                .Include(v => v.MetodoPago)
                .Where(v => v.ClienteId == cliente.Id && v.Activo)
                .OrderByDescending(v => v.FechaVenta)
                .ToListAsync();

            return View(compras);
        }

        // GET: /Compras/Details/5
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null) return NotFound();

            var compra = await _context.Ventas
                .Include(v => v.Cliente)
                .Include(v => v.MetodoPago)
                .Include(v => v.Detalles)!.ThenInclude(d => d.Producto)
                .FirstOrDefaultAsync(m => m.Id == id && m.Activo);

            if (compra == null) return NotFound();

            var userId = _userManager.GetUserId(User);
            if (compra.Cliente?.ApplicationUserId != userId)
            {
                return Forbid(); // Evita Broken Access Control
            }

            return View(compra);
        }
    }
}
