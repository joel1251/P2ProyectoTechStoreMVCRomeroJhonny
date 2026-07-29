using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TechStoreMVC.Data;
using TechStoreMVC.Models;
using TechStoreMVC.Services;

namespace TechStoreMVC.Controllers
{
    /// <summary>
    /// Puente entre las pasarelas y el checkout.
    ///
    /// Las URLs de retorno y cancelación son las que TechStore entrega a PayPal
    /// y PayPhone al abrir la orden. Reciben identificadores públicos —nunca
    /// montos ni estados— porque el importe y el resultado se verifican siempre
    /// consultando al proveedor desde el servidor.
    /// </summary>
    [Authorize(Roles = "Cliente")]
    public class PagosController : Controller
    {
        private readonly AppDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly ICheckoutService _checkout;
        private readonly IAuditService _auditoria;

        public PagosController(
            AppDbContext context,
            UserManager<ApplicationUser> userManager,
            ICheckoutService checkout,
            IAuditService auditoria)
        {
            _context = context;
            _userManager = userManager;
            _checkout = checkout;
            _auditoria = auditoria;
        }

        /// <summary>
        /// Retorno de la pasarela tras la aprobación del comprador.
        ///
        /// PayPal devuelve <c>token</c> (id de la orden); PayPhone devuelve
        /// <c>id</c> y <c>clientTransactionId</c>. Se aceptan ambos nombres.
        /// El estado "aprobado" que trae la URL es solo una pista: la verdad se
        /// obtiene capturando contra el proveedor.
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> Retorno(
            string? token = null, string? id = null, string? clientTransactionId = null)
        {
            var ventaId = HttpContext.Session.GetInt32("VentaEnCurso");
            if (ventaId == null)
            {
                TempData["Error"] = "No hay un pedido en curso en esta sesión.";
                return RedirectToAction("Index", "Carrito");
            }

            var referencia = token ?? id;
            var userId = _userManager.GetUserId(User)!;

            var resultado = await _checkout.ConfirmarPagoAsync(userId, ventaId.Value, referencia);

            if (resultado.Exito)
            {
                // Solo aquí se vacía el carrito: el pago está confirmado.
                HttpContext.Session.Remove("Carrito");
                HttpContext.Session.Remove("VentaEnCurso");
                TempData["Success"] = resultado.Mensaje;
                return RedirectToAction("Confirmacion", "Carrito", new { id = resultado.VentaId });
            }

            TempData["Error"] = resultado.Error;
            return RedirectToAction(nameof(Estado), new { id = ventaId.Value });
        }

        /// <summary>Cancelación desde la pasarela: libera el stock reservado.</summary>
        [HttpGet]
        public async Task<IActionResult> Cancelacion()
        {
            var ventaId = HttpContext.Session.GetInt32("VentaEnCurso");
            if (ventaId == null)
            {
                TempData["Error"] = "No hay un pedido en curso en esta sesión.";
                return RedirectToAction("Index", "Carrito");
            }

            var userId = _userManager.GetUserId(User)!;
            var resultado = await _checkout.CancelarAsync(
                userId, ventaId.Value, "El comprador canceló el pago en la pasarela.");

            HttpContext.Session.Remove("VentaEnCurso");

            if (resultado.Exito)
                TempData["Success"] = "Cancelaste el pago. Tus productos siguen en el carrito y el stock fue liberado.";
            else
                TempData["Error"] = resultado.Error;

            return RedirectToAction("Index", "Carrito");
        }

        /// <summary>Estado de un pedido: permite reintentar o cancelar.</summary>
        [HttpGet]
        public async Task<IActionResult> Estado(int id)
        {
            var venta = await _context.Ventas
                .AsNoTracking()
                .Include(v => v.Cliente)
                .Include(v => v.MetodoPago)
                .Include(v => v.Transacciones)
                .Include(v => v.Detalles)!.ThenInclude(d => d.Producto)
                .FirstOrDefaultAsync(v => v.Id == id);

            if (venta == null) return NotFound();

            var userId = _userManager.GetUserId(User);
            if (venta.Cliente?.ApplicationUserId != userId)
            {
                await _auditoria.RegistrarAsync(
                    AccionAuditoria.AccesoDenegado, ResultadoAuditoria.Denegado, "Venta", id.ToString(),
                    "Intento de ver el estado de un pedido ajeno.");
                return Forbid();
            }

            return View(venta);
        }

        /// <summary>Reintento manual de la captura para un pedido pendiente.</summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Reintentar(int id)
        {
            var userId = _userManager.GetUserId(User)!;
            var resultado = await _checkout.ConfirmarPagoAsync(userId, id, null);

            if (resultado.Exito)
            {
                HttpContext.Session.Remove("Carrito");
                HttpContext.Session.Remove("VentaEnCurso");
                TempData["Success"] = resultado.Mensaje;
                return RedirectToAction("Confirmacion", "Carrito", new { id = resultado.VentaId });
            }

            TempData["Error"] = resultado.Error;
            return RedirectToAction(nameof(Estado), new { id });
        }

        /// <summary>Cancelación explícita desde la pantalla de estado.</summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Cancelar(int id)
        {
            var userId = _userManager.GetUserId(User)!;
            var resultado = await _checkout.CancelarAsync(userId, id, "Cancelado por el cliente.");

            HttpContext.Session.Remove("VentaEnCurso");

            if (resultado.Exito) TempData["Success"] = resultado.Mensaje;
            else TempData["Error"] = resultado.Error;

            return RedirectToAction(nameof(Estado), new { id });
        }

        // ══════════════════════════════════════════════════════════════════
        //  SIMULADOR (laboratorio)
        // ══════════════════════════════════════════════════════════════════

        /// <summary>
        /// Pantalla de la pasarela simulada. Permite recorrer explícitamente los
        /// dos caminos que exige la rúbrica —pago aprobado y pago cancelado—
        /// sin depender de credenciales externas.
        /// </summary>
        [HttpGet]
        public IActionResult Simulador(string referencia, string retorno, string cancelacion)
        {
            var ventaId = HttpContext.Session.GetInt32("VentaEnCurso");
            if (ventaId == null)
            {
                TempData["Error"] = "No hay un pedido en curso en esta sesión.";
                return RedirectToAction("Index", "Carrito");
            }

            ViewBag.Referencia = referencia;
            ViewBag.VentaId = ventaId.Value;

            var venta = _context.Ventas.AsNoTracking().FirstOrDefault(v => v.Id == ventaId.Value);
            ViewBag.Total = venta?.Total ?? 0m;

            return View();
        }

        // ══════════════════════════════════════════════════════════════════
        //  PAYPAL SMART BUTTONS
        // ══════════════════════════════════════════════════════════════════
        
        [HttpGet]
        public IActionResult PayPalBoton(int ventaId, string ordenId)
        {
            var ventaEnSesion = HttpContext.Session.GetInt32("VentaEnCurso");
            if (ventaEnSesion == null || ventaEnSesion != ventaId)
            {
                TempData["Error"] = "No hay un pedido en curso valido en esta sesión.";
                return RedirectToAction("Index", "Carrito");
            }

            var venta = _context.Ventas.AsNoTracking().FirstOrDefault(v => v.Id == ventaId);
            if (venta == null) return NotFound();

            ViewBag.VentaId = ventaId;
            ViewBag.OrdenId = ordenId;
            ViewBag.Total = venta.Total;
            
            // Pasamos el ClientId desde la configuración (a través de ViewBag) para el SDK.
            // Esto asume que PayPalProviderOptions está inyectado, pero podemos sacarlo 
            // de IConfiguration directamente. Para simplificar, inyectemos IConfiguration en el controlador.
            // O mejor, podemos usar IConfiguration directamente en la Vista con @inject IConfiguration.

            return View();
        }
    }
}
