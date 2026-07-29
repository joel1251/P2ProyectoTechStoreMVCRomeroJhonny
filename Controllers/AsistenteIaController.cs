using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using TechStoreMVC.Data;
using TechStoreMVC.Services;

namespace TechStoreMVC.Controllers
{
    /// <summary>
    /// Asistente de IA local (Ollama) para el equipo comercial.
    ///
    /// Dos funciones concretas y verificables:
    ///   • Ficha comercial de un producto real del catálogo.
    ///   • Diagnóstico del desempeño de ventas con recomendaciones de inventario.
    ///
    /// Si Ollama no está disponible la vista lo explica y ofrece los comandos
    /// exactos para levantarlo; en ningún caso se propaga una excepción.
    /// <summary>
    /// Asistente de IA local (Ollama) para el equipo comercial y clientes.
    /// </summary>
    [Authorize(Roles = "Administrador,Supervisor,Vendedor,Cliente")]
    public class AsistenteIaController : Controller
    {
        private readonly IOllamaService _ollama;
        private readonly AppDbContext _context;

        public AsistenteIaController(IOllamaService ollama, AppDbContext context)
        {
            _ollama = ollama;
            _context = context;
        }

        [HttpGet]
        public async Task<IActionResult> Index()
        {
            await CargarContextoAsync();
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> FichaProducto(int productoId)
        {
            var respuesta = await _ollama.GenerarFichaProductoAsync(productoId);

            ViewBag.Respuesta = respuesta;
            ViewBag.ProductoSeleccionado = productoId;
            ViewBag.Funcion = "ficha";

            await CargarContextoAsync();
            return View(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ResumenComercial()
        {
            var respuesta = await _ollama.ResumirDesempenoComercialAsync();

            ViewBag.Respuesta = respuesta;
            ViewBag.Funcion = "resumen";

            await CargarContextoAsync();
            return View(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ChatLibre(string pregunta)
        {
            if (string.IsNullOrWhiteSpace(pregunta))
            {
                ViewBag.ErrorChatLibre = "Debes ingresar una pregunta válida.";
            }
            else
            {
                var respuesta = await _ollama.ChatLibreAsync(pregunta);
                ViewBag.RespuestaChatLibre = respuesta;
                ViewBag.PreguntaRealizada = pregunta;
            }

            ViewBag.Funcion = "chatlibre";

            await CargarContextoAsync();
            return View(nameof(Index));
        }

        /// <summary>Diagnóstico del servicio, útil durante la defensa.</summary>
        [HttpGet]
        public async Task<IActionResult> Estado()
        {
            var estado = await _ollama.ObtenerEstadoAsync();
            return View(estado);
        }

        private async Task CargarContextoAsync()
        {
            ViewBag.Estado = await _ollama.ObtenerEstadoAsync();

            // Se ofrece un conjunto acotado: el desplegable no debe traer 500 filas.
            ViewBag.Productos = new SelectList(
                await _context.Productos
                    .AsNoTracking()
                    .OrderByDescending(p => p.Stock)
                    .Select(p => new { p.Id, Etiqueta = p.Nombre + " — $" + p.Precio })
                    .Take(50)
                    .ToListAsync(),
                "Id", "Etiqueta");
        }
    }
}
