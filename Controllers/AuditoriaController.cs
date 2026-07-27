using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TechStoreMVC.Data;
using TechStoreMVC.Models;

namespace TechStoreMVC.Controllers
{
    /// <summary>
    /// Consulta de la bitácora. Solo lectura y solo para Administrador: la
    /// evidencia no se edita ni se borra desde la aplicación.
    ///
    /// La paginación se delega a PostgreSQL (Skip/Take → OFFSET/LIMIT) porque la
    /// bitácora crece sin techo.
    /// </summary>
    [Authorize(Roles = "Administrador")]
    public class AuditoriaController : Controller
    {
        private const int TamanioPagina = 25;

        private readonly AppDbContext _context;

        public AuditoriaController(AppDbContext context)
        {
            _context = context;
        }

        [HttpGet]
        public async Task<IActionResult> Index(
            string? accion = null,
            string? resultado = null,
            string? usuario = null,
            int pagina = 1)
        {
            if (pagina < 1) pagina = 1;

            var consulta = _context.AuditLogs.AsNoTracking().AsQueryable();

            if (!string.IsNullOrWhiteSpace(accion))
                consulta = consulta.Where(a => a.Accion == accion);

            if (!string.IsNullOrWhiteSpace(resultado))
                consulta = consulta.Where(a => a.Resultado == resultado);

            if (!string.IsNullOrWhiteSpace(usuario))
                consulta = consulta.Where(a => a.Usuario.Contains(usuario));

            var total = await consulta.CountAsync();

            var registros = await consulta
                .OrderByDescending(a => a.Fecha)
                .ThenByDescending(a => a.Id)
                .Skip((pagina - 1) * TamanioPagina)
                .Take(TamanioPagina)
                .ToListAsync();

            ViewBag.Pagina = pagina;
            ViewBag.TotalPaginas = (int)Math.Ceiling(total / (double)TamanioPagina);
            ViewBag.Total = total;
            ViewBag.FiltroAccion = accion;
            ViewBag.FiltroResultado = resultado;
            ViewBag.FiltroUsuario = usuario;

            ViewBag.Acciones = await _context.AuditLogs
                .AsNoTracking()
                .Select(a => a.Accion)
                .Distinct()
                .OrderBy(a => a)
                .ToListAsync();

            return View(registros);
        }

        /// <summary>Resumen para la defensa: conteos por acción y resultado.</summary>
        [HttpGet]
        public async Task<IActionResult> Resumen()
        {
            var porAccion = await _context.AuditLogs
                .AsNoTracking()
                .GroupBy(a => new { a.Accion, a.Resultado })
                .Select(g => new ResumenAuditoria
                {
                    Accion = g.Key.Accion,
                    Resultado = g.Key.Resultado,
                    Cantidad = g.Count(),
                    UltimaVez = g.Max(x => x.Fecha)
                })
                .OrderByDescending(x => x.Cantidad)
                .ToListAsync();

            ViewBag.TotalRegistros = await _context.AuditLogs.CountAsync();

            return View(porAccion);
        }
    }

    public class ResumenAuditoria
    {
        public string Accion { get; set; } = string.Empty;
        public string Resultado { get; set; } = string.Empty;
        public int Cantidad { get; set; }
        public DateTime UltimaVez { get; set; }
    }
}
