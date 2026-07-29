using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TechStoreMVC.Data;
using TechStoreMVC.Models;
using TechStoreMVC.Services;
using TechStoreMVC.ViewModels;

namespace TechStoreMVC.Controllers
{
    /// <summary>
    /// Carrito y checkout.
    ///
    /// AUTORIZACIÓN: la clase entera exige el rol <c>Cliente</c>. Comprar es una
    /// acción del comprador; un administrador o un vendedor que quiera registrar
    /// una venta lo hace por el módulo Ventas, no simulando ser cliente.
    ///
    /// GET SIN ESCRITURA: ninguna acción GET modifica la base. El perfil de
    /// Cliente ya no se crea "defensivamente" al abrir el checkout —eso convertía
    /// una simple visita en una inserción— sino que se exige que exista, y se
    /// crea únicamente en el POST que inicia el pago.
    /// </summary>
    [Authorize(Roles = "Cliente")]
    public class CarritoController : Controller
    {
        private const string ClaveSesionCarrito = "Carrito";
        private const string ClaveSesionIdempotencia = "CheckoutIdempotencia";

        private readonly AppDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly ICheckoutService _checkout;
        private readonly IAuditService _auditoria;

        public CarritoController(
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

        // ── Carrito en sesión ─────────────────────────────────────────────
        private CarritoViewModel GetCarrito()
        {
            var json = HttpContext.Session.GetString(ClaveSesionCarrito);
            if (string.IsNullOrEmpty(json)) return new CarritoViewModel();

            try
            {
                return JsonSerializer.Deserialize<CarritoViewModel>(json) ?? new CarritoViewModel();
            }
            catch
            {
                return new CarritoViewModel();
            }
        }

        private void SaveCarrito(CarritoViewModel carrito)
            => HttpContext.Session.SetString(ClaveSesionCarrito, JsonSerializer.Serialize(carrito));

        // GET: /Carrito
        public IActionResult Index()
        {
            HttpContext.Session.Remove(ClaveSesionIdempotencia);
            return View(GetCarrito());
        }

        // POST: /Carrito/Agregar
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Agregar(int productoId, int cantidad = 1)
        {
            if (cantidad <= 0)
            {
                TempData["Error"] = "La cantidad debe ser mayor que cero.";
                return RedirectToAction("Details", "Tienda", new { id = productoId });
            }

            var producto = await _context.Productos
                .AsNoTracking()
                .FirstOrDefaultAsync(p => p.Id == productoId);

            if (producto == null)
            {
                TempData["Error"] = "El producto no existe o está inactivo.";
                return RedirectToAction("Index", "Tienda");
            }

            if (producto.Stock <= 0)
            {
                TempData["Error"] = $"El producto '{producto.Nombre}' no tiene stock disponible.";
                return RedirectToAction("Details", "Tienda", new { id = productoId });
            }

            var carrito = GetCarrito();
            var itemExistente = carrito.Items.FirstOrDefault(i => i.ProductoId == productoId);
            var cantidadFinal = itemExistente != null ? itemExistente.Cantidad + cantidad : cantidad;

            if (cantidadFinal > producto.Stock)
            {
                TempData["Error"] = $"No hay suficiente stock. Stock disponible: {producto.Stock}.";
                return RedirectToAction("Details", "Tienda", new { id = productoId });
            }

            if (itemExistente != null)
            {
                itemExistente.Cantidad = cantidadFinal;
                itemExistente.PrecioUnitario = producto.Precio;   // refresca el precio mostrado
            }
            else
            {
                carrito.Items.Add(new CarritoItemViewModel
                {
                    ProductoId = productoId,
                    NombreProducto = producto.Nombre,
                    PrecioUnitario = producto.Precio,
                    Cantidad = cantidad
                });
            }

            SaveCarrito(carrito);
            TempData["Success"] = $"Producto '{producto.Nombre}' agregado al carrito.";
            return RedirectToAction(nameof(Index));
        }

        // POST: /Carrito/ActualizarCantidad
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ActualizarCantidad(int productoId, int cantidad)
        {
            if (cantidad <= 0) return RedirectToAction(nameof(Quitar), new { productoId });

            var producto = await _context.Productos.AsNoTracking()
                .FirstOrDefaultAsync(p => p.Id == productoId);

            if (producto == null)
            {
                TempData["Error"] = "Producto no encontrado.";
                return RedirectToAction(nameof(Index));
            }

            if (cantidad > producto.Stock)
            {
                TempData["Error"] = $"Cantidad solicitada supera el stock disponible ({producto.Stock}).";
                return RedirectToAction(nameof(Index));
            }

            var carrito = GetCarrito();
            var item = carrito.Items.FirstOrDefault(i => i.ProductoId == productoId);
            if (item != null)
            {
                item.Cantidad = cantidad;
                item.PrecioUnitario = producto.Precio;
                SaveCarrito(carrito);
                TempData["Success"] = "Cantidad actualizada.";
            }

            return RedirectToAction(nameof(Index));
        }

        // POST: /Carrito/Quitar
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Quitar(int productoId)
        {
            var carrito = GetCarrito();
            var item = carrito.Items.FirstOrDefault(i => i.ProductoId == productoId);
            if (item != null)
            {
                carrito.Items.Remove(item);
                SaveCarrito(carrito);
                TempData["Success"] = "Producto retirado del carrito.";
            }
            return RedirectToAction(nameof(Index));
        }

        // ══════════════════════════════════════════════════════════════════
        //  CHECKOUT
        // ══════════════════════════════════════════════════════════════════

        /// <summary>
        /// GET: /Carrito/Checkout — SOLO LECTURA.
        ///
        /// Revaloriza el carrito contra la base y emite la clave de idempotencia
        /// que viajará en el formulario. La clave se guarda además en la sesión
        /// para que recargar la página (F5) no genere una clave nueva y, por
        /// tanto, no habilite una segunda compra del mismo pedido.
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> Checkout()
        {
            var carrito = GetCarrito();
            if (carrito.Items.Count == 0)
            {
                TempData["Error"] = "Tu carrito de compras está vacío.";
                return RedirectToAction(nameof(Index));
            }

            var userId = _userManager.GetUserId(User)!;

            var clave = HttpContext.Session.GetString(ClaveSesionIdempotencia);
            if (string.IsNullOrWhiteSpace(clave))
            {
                clave = Guid.NewGuid().ToString("N");
                HttpContext.Session.SetString(ClaveSesionIdempotencia, clave);
            }

            var resumen = await _checkout.PrepararResumenAsync(userId, carrito, clave);

            if (resumen.Cliente == null)
            {
                // No se crea el perfil aquí: un GET no debe escribir. Se avisa y
                // el POST de inicio de pago lo creará si hace falta.
                ViewBag.AvisoPerfil =
                    "Tu usuario aún no tiene perfil de Cliente. Se creará automáticamente al confirmar la compra.";
            }

            await _auditoria.RegistrarAsync(
                AccionAuditoria.CheckoutIniciado, ResultadoAuditoria.Exito, "Carrito", null,
                $"Resumen de checkout con {resumen.Lineas.Count} lineas por {resumen.Total:F2} USD.");

            return View(resumen);
        }

        /// <summary>
        /// POST: /Carrito/IniciarPago — crea la venta pendiente, reserva stock y
        /// abre la orden en la pasarela. Único punto donde el checkout escribe.
        /// </summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> IniciarPago(
            int metodoPagoId, string proveedor, string claveIdempotencia)
        {
            var carrito = GetCarrito();
            if (carrito.Items.Count == 0)
            {
                TempData["Error"] = "Tu carrito de compras está vacío.";
                return RedirectToAction(nameof(Index));
            }

            // La clave debe ser exactamente la emitida en el GET: así un POST
            // fabricado a mano con otra clave no puede duplicar la compra.
            var claveEnSesion = HttpContext.Session.GetString(ClaveSesionIdempotencia);
            if (string.IsNullOrWhiteSpace(claveEnSesion) ||
                !string.Equals(claveEnSesion, claveIdempotencia, StringComparison.Ordinal))
            {
                TempData["Error"] = "La sesión de compra expiró o no es válida. Revisa tu carrito y vuelve a confirmar.";
                return RedirectToAction(nameof(Checkout));
            }

            var userId = _userManager.GetUserId(User)!;
            await AsegurarPerfilClienteAsync(userId);

            var urlRetorno = Url.Action("Retorno", "Pagos", null, Request.Scheme)!;
            var urlCancelacion = Url.Action("Cancelacion", "Pagos", null, Request.Scheme)!;

            var resultado = await _checkout.IniciarPagoAsync(
                userId, carrito, metodoPagoId, proveedor, claveIdempotencia,
                urlRetorno, urlCancelacion);

            if (!resultado.Exito)
            {
                HttpContext.Session.Remove(ClaveSesionIdempotencia);
                TempData["Error"] = resultado.Error;
                if (resultado.Advertencias.Count > 0)
                    TempData["Advertencias"] = JsonSerializer.Serialize(resultado.Advertencias);
                return RedirectToAction(nameof(Checkout));
            }

            // El pedido quedó registrado: la clave usada ya no puede reutilizarse.
            HttpContext.Session.Remove(ClaveSesionIdempotencia);

            if (resultado.YaPagada)
            {
                HttpContext.Session.Remove(ClaveSesionCarrito);
                TempData["Success"] = resultado.Mensaje;
                return RedirectToAction(nameof(Confirmacion), new { id = resultado.VentaId });
            }

            // El carrito se limpia solo cuando el pago se confirma; si el cliente
            // abandona la pasarela conserva sus productos.
            if (!string.IsNullOrWhiteSpace(resultado.UrlAprobacion))
            {
                HttpContext.Session.SetInt32("VentaEnCurso", resultado.VentaId!.Value);
                return Redirect(resultado.UrlAprobacion);
            }

            TempData["Success"] = resultado.Mensaje;
            return RedirectToAction("Estado", "Pagos", new { id = resultado.VentaId });
        }

        /// <summary>POST: /Carrito/CancelarPedido — libera el stock reservado.</summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CancelarPedido(int id)
        {
            var userId = _userManager.GetUserId(User)!;
            var resultado = await _checkout.CancelarAsync(userId, id, "Cancelado por el cliente desde el carrito.");

            if (resultado.Exito) TempData["Success"] = resultado.Mensaje;
            else TempData["Error"] = resultado.Error;

            return RedirectToAction(nameof(Index));
        }

        // GET: /Carrito/Confirmacion/5
        [HttpGet]
        public async Task<IActionResult> Confirmacion(int id)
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
                    "Intento de ver la confirmacion de un pedido ajeno.");
                return Forbid();
            }

            return View(venta);
        }

        // ── Helpers ───────────────────────────────────────────────────────

        /// <summary>
        /// Crea el perfil de Cliente si el usuario aún no lo tiene. Se invoca
        /// solo desde acciones POST.
        /// </summary>
        private async Task AsegurarPerfilClienteAsync(string userId)
        {
            var existe = await _context.Clientes.AnyAsync(c => c.ApplicationUserId == userId);
            if (existe) return;

            var appUser = await _userManager.GetUserAsync(User);

            _context.Clientes.Add(new Cliente
            {
                Nombre = appUser?.NombreCompleto ?? appUser?.UserName ?? "Cliente Comprador",
                Cedula = "0999999999",
                Telefono = appUser?.PhoneNumber ?? "+593-99-999-9999",
                Activo = true,
                FechaCreacion = DateTime.UtcNow,
                ApplicationUserId = userId
            });

            await _context.SaveChangesAsync();

            await _auditoria.RegistrarAsync(
                AccionAuditoria.EntidadCreada, ResultadoAuditoria.Exito, "Cliente", userId,
                "Perfil de Cliente creado automaticamente al iniciar el primer pago.");
        }
    }
}
