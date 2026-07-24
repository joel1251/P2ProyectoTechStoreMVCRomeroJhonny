using System.Diagnostics;
using System.IO;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TechStoreMVC.Data;
using TechStoreMVC.Models;
using TechStoreMVC.ViewModels;

namespace TechStoreMVC.Controllers;

[Authorize]
public class HomeController : Controller
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly AppDbContext _context;

    public HomeController(UserManager<ApplicationUser> userManager, AppDbContext context)
    {
        _userManager = userManager;
        _context     = context;
    }

    public IActionResult Index()
    {
        return View();
    }

    public IActionResult Privacy()
    {
        return View();
    }

    // ── Panel de Administración (solo Administrador) ──────────────────────
    [Authorize(Roles = "Administrador")]
    public IActionResult PanelAdministracion()
    {
        return View();
    }

    // ── Pruebas de Permisos (todos los roles autenticados) ─────────────────
    public async Task<IActionResult> PruebasPermisos()
    {
        var user  = await _userManager.GetUserAsync(User);
        var roles = user != null ? await _userManager.GetRolesAsync(user) : new List<string>();
        ViewBag.Usuario = user?.NombreCompleto ?? user?.Email ?? "Desconocido";
        ViewBag.Email   = user?.Email ?? "";
        ViewBag.Roles   = roles;
        return View();
    }

    // Helpers para leer/escribir metadatos del seeder
    private SeederMetadataFile? LeerMetadatosSeeder()
    {
        try
        {
            var ruta = Path.Combine(Directory.GetCurrentDirectory(), "seeder_metadata.json");
            if (System.IO.File.Exists(ruta))
            {
                var json = System.IO.File.ReadAllText(ruta);
                return JsonSerializer.Deserialize<SeederMetadataFile>(json);
            }
            
            var parentDir = Directory.GetParent(Directory.GetCurrentDirectory())?.FullName;
            if (!string.IsNullOrEmpty(parentDir))
            {
                var rutaPadre = Path.Combine(parentDir, "seeder_metadata.json");
                if (System.IO.File.Exists(rutaPadre))
                {
                    var json = System.IO.File.ReadAllText(rutaPadre);
                    return JsonSerializer.Deserialize<SeederMetadataFile>(json);
                }
            }
        }
        catch {}
        return null;
    }

    private void GuardarMetadatosSeeder(string duracion)
    {
        try
        {
            var datos = new SeederMetadataFile
            {
                FechaUltimaGeneracion = DateTime.UtcNow.ToString("o"),
                Duracion = duracion
            };
            var json = JsonSerializer.Serialize(datos, new JsonSerializerOptions { WriteIndented = true });
            
            var ruta = Path.Combine(Directory.GetCurrentDirectory(), "seeder_metadata.json");
            System.IO.File.WriteAllText(ruta, json);

            var parentDir = Directory.GetParent(Directory.GetCurrentDirectory())?.FullName;
            if (!string.IsNullOrEmpty(parentDir))
            {
                var rutaPadre = Path.Combine(parentDir, "seeder_metadata.json");
                System.IO.File.WriteAllText(rutaPadre, json);
            }
        }
        catch {}
    }

    private class SeederMetadataFile
    {
        public string? FechaUltimaGeneracion { get; set; }
        public string? Duracion { get; set; }
    }

    // ── Generar Datos Masivos (GET — formulario de confirmación) ───────────
    [Authorize(Roles = "Administrador")]
    [HttpGet]
    public async Task<IActionResult> GenerarDatosMasivos()
    {
        var model = new GenerarDatosMasivosViewModel
        {
            TotalCategorias = await _context.Categorias.IgnoreQueryFilters().CountAsync(),
            TotalProductos  = await _context.Productos.IgnoreQueryFilters().CountAsync(),
            TotalClientes   = await _context.Clientes.IgnoreQueryFilters().CountAsync(),
            TotalVentas     = await _context.Ventas.IgnoreQueryFilters().CountAsync(),
            TotalDetalleVentas = await _context.DetalleVentas.IgnoreQueryFilters().CountAsync()
        };

        var metadatos = LeerMetadatosSeeder();
        if (metadatos != null)
        {
            if (DateTime.TryParse(metadatos.FechaUltimaGeneracion, out var fecha))
            {
                model.FechaUltimaGeneracion = fecha.ToLocalTime();
            }
            model.DuracionUltimaGeneracion = metadatos.Duracion;
        }

        return View(model);
    }

    // ── Generar Datos Masivos (POST — ejecuta el seeder) ──────────────────
    [Authorize(Roles = "Administrador")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(long.MaxValue)]
    public async Task<IActionResult> GenerarDatosMasivos(string confirmarText, bool confirmarBorrado, bool confirmarRegeneracion, bool modoPrueba = false)
    {
        var totalCategorias = await _context.Categorias.IgnoreQueryFilters().CountAsync();
        var totalProductos  = await _context.Productos.IgnoreQueryFilters().CountAsync();
        var totalClientes   = await _context.Clientes.IgnoreQueryFilters().CountAsync();
        var totalVentas     = await _context.Ventas.IgnoreQueryFilters().CountAsync();
        var totalDetalles   = await _context.DetalleVentas.IgnoreQueryFilters().CountAsync();

        bool yaPoblada = totalCategorias > 0 || totalProductos > 0 || totalClientes > 0 || totalVentas > 0 || totalDetalles > 0;

        if (yaPoblada)
        {
            if (!confirmarBorrado || !confirmarRegeneracion || confirmarText != "REGENERAR")
            {
                TempData["Error"] = "Para regenerar la base de datos debes marcar ambas casillas de confirmación y escribir exactamente 'REGENERAR'.";
                return RedirectToAction(nameof(GenerarDatosMasivos));
            }
            
            // Forzar limpieza total para la nueva carga
            _context.ChangeTracker.Clear();
            await _context.Database.ExecuteSqlRawAsync("TRUNCATE TABLE \"DetalleVentas\", \"Ventas\", \"Productos\", \"Categorias\", \"Clientes\", \"Proveedores\" RESTART IDENTITY CASCADE;");
        }
        else
        {
            if (confirmarText != "CONFIRMAR")
            {
                TempData["Error"] = "Debes escribir CONFIRMAR para ejecutar el seeder masivo.";
                return RedirectToAction(nameof(GenerarDatosMasivos));
            }
        }

        try
        {
            var resultado = await MassiveDataSeeder.SeedAsync(_context, modoPrueba);
            
            // Guardar metadatos de esta ejecución
            GuardarMetadatosSeeder(resultado.TiempoFormateado);
            
            return View("ResultadoSeeder", resultado);
        }
        catch (Exception ex)
        {
            ViewBag.ErrorDetalle = ex.Message;
            TempData["Error"] = $"Error durante la generación de datos: {ex.Message}";
            return RedirectToAction(nameof(GenerarDatosMasivos));
        }
    }

    // ── Error ──────────────────────────────────────────────────────────────
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    [AllowAnonymous]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}
