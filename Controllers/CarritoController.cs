using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using TechStoreMVC.Data;
using TechStoreMVC.Models;
using TechStoreMVC.ViewModels;

namespace TechStoreMVC.Controllers
{
    [Authorize]
    public class CarritoController : Controller
    {
        private readonly AppDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;

        public CarritoController(AppDbContext context, UserManager<ApplicationUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        // Helpers para manejar el carrito en Sesión
        private CarritoViewModel GetCarrito()
        {
            var json = HttpContext.Session.GetString("Carrito");
            if (string.IsNullOrEmpty(json))
            {
                return new CarritoViewModel();
            }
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
        {
            var json = JsonSerializer.Serialize(carrito);
            HttpContext.Session.SetString("Carrito", json);
        }

        // GET: /Carrito
        public IActionResult Index()
        {
            var carrito = GetCarrito();
            return View(carrito);
        }

        // POST: /Carrito/Agregar
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Agregar(int productoId, int cantidad = 1)
        {
            var producto = await _context.Productos
                .Include(p => p.Categoria)
                .FirstOrDefaultAsync(p => p.Id == productoId && p.Activo);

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

            int cantidadFinal = cantidad;
            if (itemExistente != null)
            {
                cantidadFinal = itemExistente.Cantidad + cantidad;
            }

            if (cantidadFinal > producto.Stock)
            {
                TempData["Error"] = $"No hay suficiente stock. Stock disponible: {producto.Stock}.";
                return RedirectToAction("Details", "Tienda", new { id = productoId });
            }

            if (itemExistente != null)
            {
                itemExistente.Cantidad = cantidadFinal;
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
            if (cantidad <= 0)
            {
                return RedirectToAction(nameof(Quitar), new { productoId });
            }

            var producto = await _context.Productos.FirstOrDefaultAsync(p => p.Id == productoId && p.Activo);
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

        // GET: /Carrito/Checkout
        [Authorize]
        public async Task<IActionResult> Checkout()
        {
            var carrito = GetCarrito();
            if (!carrito.Items.Any())
            {
                TempData["Error"] = "Tu carrito de compras está vacío.";
                return RedirectToAction(nameof(Index));
            }

            var userId = _userManager.GetUserId(User);
            var cliente = await _context.Clientes
                .FirstOrDefaultAsync(c => c.ApplicationUserId == userId && c.Activo);

            // Crear perfil de cliente si no existe (defensivo)
            if (cliente == null)
            {
                var appUser = await _userManager.GetUserAsync(User);
                cliente = new Cliente
                {
                    Nombre = appUser?.NombreCompleto ?? appUser?.UserName ?? "Cliente Comprador",
                    Cedula = "0999999999",
                    Telefono = appUser?.PhoneNumber ?? "+593-99-999-9999",
                    Activo = true,
                    FechaCreacion = DateTime.UtcNow,
                    ApplicationUserId = userId
                };
                _context.Clientes.Add(cliente);
                await _context.SaveChangesAsync();
            }

            ViewBag.Cliente = cliente;
            ViewBag.MetodosPago = new SelectList(
                await _context.MetodosPago.Where(m => m.Activo).OrderBy(m => m.Nombre).ToListAsync(),
                "Id", "Nombre"
            );

            return View(carrito);
        }

        // POST: /Carrito/ConfirmarCheckout
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize]
        public async Task<IActionResult> ConfirmarCheckout(int metodoPagoId)
        {
            var carrito = GetCarrito();
            if (!carrito.Items.Any())
            {
                TempData["Error"] = "Tu carrito de compras está vacío.";
                return RedirectToAction(nameof(Index));
            }

            var userId = _userManager.GetUserId(User);
            var cliente = await _context.Clientes
                .FirstOrDefaultAsync(c => c.ApplicationUserId == userId && c.Activo);

            if (cliente == null)
            {
                var appUser = await _userManager.GetUserAsync(User);
                cliente = new Cliente
                {
                    Nombre = appUser?.NombreCompleto ?? appUser?.UserName ?? "Cliente Comprador",
                    Cedula = "0999999999",
                    Telefono = appUser?.PhoneNumber ?? "+593-99-999-9999",
                    Activo = true,
                    FechaCreacion = DateTime.UtcNow,
                    ApplicationUserId = userId
                };
                _context.Clientes.Add(cliente);
                await _context.SaveChangesAsync();
            }

            var metodoPago = await _context.MetodosPago.FirstOrDefaultAsync(m => m.Id == metodoPagoId && m.Activo);
            if (metodoPago == null)
            {
                TempData["Error"] = "Por favor selecciona un método de pago válido.";
                return RedirectToAction(nameof(Checkout));
            }

            using (var transaction = await _context.Database.BeginTransactionAsync())
            {
                try
                {
                    // 1. Crear la venta
                    var venta = new Venta
                    {
                        ClienteId = cliente.Id,
                        MetodoPagoId = metodoPagoId,
                        Total = carrito.TotalGeneral,
                        FechaVenta = DateTime.UtcNow,
                        FechaCreacion = DateTime.UtcNow,
                        Activo = true
                    };

                    _context.Ventas.Add(venta);
                    await _context.SaveChangesAsync(); // Generar Venta.Id

                    // 2. Procesar detalles y stock
                    var detalles = new List<DetalleVenta>();
                    foreach (var item in carrito.Items)
                    {
                        var producto = await _context.Productos.FirstOrDefaultAsync(p => p.Id == item.ProductoId && p.Activo);
                        if (producto == null)
                        {
                            throw new Exception($"El producto '{item.NombreProducto}' ya no se encuentra disponible.");
                        }

                        if (producto.Stock < item.Cantidad)
                        {
                            throw new Exception($"Stock insuficiente para '{producto.Nombre}'. Disponible: {producto.Stock}, Solicitado: {item.Cantidad}.");
                        }

                        // Decrementar stock
                        producto.Stock -= item.Cantidad;
                        _context.Update(producto);

                        // Crear detalle
                        var detalle = new DetalleVenta
                        {
                            VentaId = venta.Id,
                            ProductoId = item.ProductoId,
                            Cantidad = item.Cantidad,
                            PrecioUnitario = item.PrecioUnitario,
                            Subtotal = item.Subtotal,
                            Activo = true,
                            FechaCreacion = DateTime.UtcNow
                        };
                        detalles.Add(detalle);

                        // Registrar Movimiento de Inventario
                        var movimiento = new MovimientoInventario
                        {
                            ProductoId = item.ProductoId,
                            Cantidad = item.Cantidad,
                            TipoMovimiento = "Salida",
                            Motivo = "Venta a cliente",
                            ReferenciaId = venta.Id,
                            FechaCreacion = DateTime.UtcNow,
                            Activo = true
                        };
                        _context.MovimientosInventario.Add(movimiento);
                    }

                    await _context.DetalleVentas.AddRangeAsync(detalles);
                    await _context.SaveChangesAsync();

                    await transaction.CommitAsync();

                    // Limpiar carrito de la sesión
                    HttpContext.Session.Remove("Carrito");

                    TempData["Success"] = "¡Tu compra ha sido procesada de manera exitosa!";
                    return RedirectToAction("Confirmacion", new { id = venta.Id });
                }
                catch (Exception ex)
                {
                    await transaction.RollbackAsync();
                    TempData["Error"] = $"Error al procesar la compra: {ex.Message}";
                    return RedirectToAction(nameof(Index));
                }
            }
        }

        // GET: /Carrito/Confirmacion/5
        public async Task<IActionResult> Confirmacion(int id)
        {
            var venta = await _context.Ventas
                .Include(v => v.Cliente)
                .Include(v => v.MetodoPago)
                .Include(v => v.Detalles)!.ThenInclude(d => d.Producto)
                .FirstOrDefaultAsync(v => v.Id == id && v.Activo);

            if (venta == null) return NotFound();

            var userId = _userManager.GetUserId(User);
            if (venta.Cliente?.ApplicationUserId != userId)
            {
                return Forbid(); // Prevenir acceso no autorizado
            }

            return View(venta);
        }
    }
}
