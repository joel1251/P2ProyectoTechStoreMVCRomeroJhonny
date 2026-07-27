using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using TechStoreMVC.Data;
using TechStoreMVC.Models;
using TechStoreMVC.Services.Pagos;
using TechStoreMVC.ViewModels;

namespace TechStoreMVC.Services
{
    /// <summary>
    /// Núcleo transaccional del checkout.
    ///
    /// Garantías que ofrece este servicio:
    ///
    /// 1. PRECIOS AUTORITATIVOS — el importe cobrado se recalcula siempre desde
    ///    la tabla Productos. Lo que viaja en la sesión del navegador es una
    ///    sugerencia, nunca la fuente de verdad.
    ///
    /// 2. STOCK CONCURRENTE — la reserva se hace con un UPDATE condicional
    ///    (<c>WHERE "Stock" >= cantidad</c>) que PostgreSQL resuelve de forma
    ///    atómica. Si dos clientes compiten por la última unidad, exactamente
    ///    uno obtiene <c>filas afectadas = 1</c> y el otro recibe un error de
    ///    stock; no hay ventana de lectura-modificación-escritura.
    ///    Los productos se procesan ordenados por Id para evitar interbloqueos.
    ///
    /// 3. DOBLE COMPRA IMPOSIBLE — la venta lleva una clave de idempotencia con
    ///    índice ÚNICO en base de datos. Un doble clic, un F5 o un reenvío del
    ///    formulario reutilizan la venta existente en lugar de crear otra.
    ///
    /// 4. ESTADOS EXPLÍCITOS — Pendiente → Pagada | Cancelada | Fallida |
    ///    Expirada. Las transiciones se hacen con UPDATE condicional sobre el
    ///    estado anterior, así que dos confirmaciones simultáneas solo pueden
    ///    cobrar una vez.
    ///
    /// 5. RESERVA CON CADUCIDAD — una venta pendiente retiene stock un tiempo
    ///    limitado; vencido el plazo, el servicio en segundo plano lo devuelve.
    /// </summary>
    public class CheckoutService : ICheckoutService
    {
        private readonly AppDbContext _context;
        private readonly IEnumerable<IProveedorPago> _proveedores;
        private readonly IAuditService _auditoria;
        private readonly PaymentsOptions _opciones;
        private readonly ILogger<CheckoutService> _logger;

        public CheckoutService(
            AppDbContext context,
            IEnumerable<IProveedorPago> proveedores,
            IAuditService auditoria,
            IOptions<PaymentsOptions> opciones,
            ILogger<CheckoutService> logger)
        {
            _context = context;
            _proveedores = proveedores;
            _auditoria = auditoria;
            _opciones = opciones.Value;
            _logger = logger;
        }

        // ═════════════════════════════════════════════════════════════════
        //  1. RESUMEN (solo lectura — apto para GET)
        // ═════════════════════════════════════════════════════════════════
        public async Task<ResumenCheckoutViewModel> PrepararResumenAsync(
            string userId, CarritoViewModel carrito, string claveIdempotencia, CancellationToken ct = default)
        {
            var resumen = new ResumenCheckoutViewModel { ClaveIdempotencia = claveIdempotencia };

            var ids = carrito.Items.Select(i => i.ProductoId).Distinct().ToList();

            var productos = await _context.Productos
                .AsNoTracking()
                .Where(p => ids.Contains(p.Id))
                .ToDictionaryAsync(p => p.Id, ct);

            foreach (var item in carrito.Items)
            {
                if (!productos.TryGetValue(item.ProductoId, out var producto))
                {
                    resumen.Lineas.Add(new LineaCheckout
                    {
                        ProductoId = item.ProductoId,
                        NombreProducto = item.NombreProducto,
                        Cantidad = item.Cantidad,
                        PrecioEnCarrito = item.PrecioUnitario,
                        PrecioActual = 0m,
                        StockDisponible = 0,
                        ProductoNoDisponible = true
                    });
                    continue;
                }

                resumen.Lineas.Add(new LineaCheckout
                {
                    ProductoId = producto.Id,
                    NombreProducto = producto.Nombre,
                    Cantidad = item.Cantidad,
                    PrecioEnCarrito = item.PrecioUnitario,
                    PrecioActual = producto.Precio,          // ← precio autoritativo
                    StockDisponible = producto.Stock
                });
            }

            resumen.Cliente = await _context.Clientes
                .AsNoTracking()
                .FirstOrDefaultAsync(c => c.ApplicationUserId == userId, ct);

            resumen.MetodosPago = await _context.MetodosPago
                .AsNoTracking()
                .OrderBy(m => m.Nombre)
                .ToListAsync(ct);

            resumen.Proveedores = _proveedores
                .Select(p => new ProveedorDisponibleViewModel
                {
                    Nombre = p.Nombre,
                    Descripcion = p.Descripcion,
                    Disponible = p.EstaDisponible,
                    MotivoNoDisponible = p.MotivoNoDisponible
                })
                .OrderBy(p => p.Disponible ? 0 : 1)
                .ThenBy(p => p.Nombre)
                .ToList();

            // Venta pendiente previa: se muestra para que el cliente la retome o
            // la cancele en lugar de acumular reservas de stock huérfanas.
            if (resumen.Cliente != null)
            {
                resumen.VentaPendiente = await _context.Ventas
                    .AsNoTracking()
                    .Where(v => v.ClienteId == resumen.Cliente.Id && v.Estado == EstadoVenta.Pendiente)
                    .OrderByDescending(v => v.Id)
                    .FirstOrDefaultAsync(ct);
            }

            return resumen;
        }

        // ═════════════════════════════════════════════════════════════════
        //  2. INICIAR PAGO
        // ═════════════════════════════════════════════════════════════════
        public async Task<ResultadoIniciarPago> IniciarPagoAsync(
            string userId,
            CarritoViewModel carrito,
            int metodoPagoId,
            string proveedorNombre,
            string claveIdempotencia,
            string urlRetorno,
            string urlCancelacion,
            CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(claveIdempotencia) || claveIdempotencia.Length < 16)
                return ResultadoIniciarPago.Falla("Solicitud invalida: falta la clave de idempotencia.");

            if (carrito.Items.Count == 0)
                return ResultadoIniciarPago.Falla("Tu carrito de compras esta vacio.");

            var proveedor = _proveedores.FirstOrDefault(
                p => string.Equals(p.Nombre, proveedorNombre, StringComparison.OrdinalIgnoreCase));

            if (proveedor == null)
                return ResultadoIniciarPago.Falla("Proveedor de pago no reconocido.");

            if (!proveedor.EstaDisponible)
                return ResultadoIniciarPago.Falla(
                    $"{proveedor.Descripcion} no esta disponible. {proveedor.MotivoNoDisponible}");

            // ── 2.1 Idempotencia: ¿esta clave ya produjo una venta? ────────
            var ventaExistente = await _context.Ventas
                .Include(v => v.Transacciones)
                .FirstOrDefaultAsync(v => v.ClaveIdempotencia == claveIdempotencia, ct);

            if (ventaExistente != null)
            {
                if (ventaExistente.Estado == EstadoVenta.Pagada)
                {
                    return new ResultadoIniciarPago
                    {
                        Exito = true,
                        YaPagada = true,
                        VentaId = ventaExistente.Id,
                        Mensaje = "Este pedido ya fue pagado. No se genero un segundo cobro."
                    };
                }

                if (ventaExistente.Estado == EstadoVenta.Pendiente)
                {
                    // Reenvío del formulario: se reutiliza la venta y su orden.
                    var transaccionVigente = ventaExistente.Transacciones?
                        .Where(t => t.Estado == EstadoTransaccionPago.Creada)
                        .OrderByDescending(t => t.Id)
                        .FirstOrDefault();

                    return new ResultadoIniciarPago
                    {
                        Exito = true,
                        VentaId = ventaExistente.Id,
                        UrlAprobacion = transaccionVigente?.Resultado,
                        Mensaje = "Recuperamos tu pedido pendiente; no se creo una compra duplicada."
                    };
                }

                return ResultadoIniciarPago.Falla(
                    $"Este pedido quedo en estado {ventaExistente.Estado}. Vuelve al carrito para iniciar uno nuevo.");
            }

            // ── 2.2 Cliente ───────────────────────────────────────────────
            var cliente = await _context.Clientes.FirstOrDefaultAsync(c => c.ApplicationUserId == userId, ct);
            if (cliente == null)
                return ResultadoIniciarPago.Falla(
                    "Tu usuario no tiene un perfil de Cliente asociado. Completa tu registro antes de comprar.");

            // ── 2.3 Método de pago ────────────────────────────────────────
            var metodoPago = await _context.MetodosPago.FirstOrDefaultAsync(m => m.Id == metodoPagoId, ct);
            if (metodoPago == null)
                return ResultadoIniciarPago.Falla("Selecciona un metodo de pago valido.");

            // ── 2.4 Revalorización desde la base ──────────────────────────
            var ids = carrito.Items.Select(i => i.ProductoId).Distinct().OrderBy(i => i).ToList();

            var productos = await _context.Productos
                .AsNoTracking()
                .Where(p => ids.Contains(p.Id))
                .ToDictionaryAsync(p => p.Id, ct);

            var advertencias = new List<string>();
            var lineas = new List<(int ProductoId, string Nombre, int Cantidad, decimal Precio)>();

            foreach (var item in carrito.Items.OrderBy(i => i.ProductoId))
            {
                if (item.Cantidad <= 0)
                    return ResultadoIniciarPago.Falla("Hay una cantidad invalida en el carrito.");

                if (!productos.TryGetValue(item.ProductoId, out var producto))
                    return ResultadoIniciarPago.Falla(
                        $"El producto '{item.NombreProducto}' ya no esta disponible. Actualiza tu carrito.");

                if (producto.Precio != item.PrecioUnitario)
                    advertencias.Add(
                        $"El precio de '{producto.Nombre}' cambio de {item.PrecioUnitario:C} a {producto.Precio:C}.");

                lineas.Add((producto.Id, producto.Nombre, item.Cantidad, producto.Precio));
            }

            // Si algún precio cambió se aborta y se pide confirmación explícita:
            // nadie debe ser cobrado por un importe que no vio en pantalla.
            if (advertencias.Count > 0)
            {
                await _auditoria.RegistrarAsync(
                    AccionAuditoria.CheckoutIniciado, ResultadoAuditoria.Fallo, "Venta", null,
                    $"Precios desactualizados en el carrito ({advertencias.Count} lineas).");

                return ResultadoIniciarPago.Falla(
                    "Los precios de tu carrito cambiaron. Revisa el resumen actualizado y vuelve a confirmar.",
                    advertencias);
            }

            var total = lineas.Sum(l => l.Precio * l.Cantidad);
            if (total <= 0)
                return ResultadoIniciarPago.Falla("El total del pedido debe ser mayor que cero.");

            // ── 2.5 Reserva atómica de stock + creación de la venta ───────
            var expiracion = DateTime.UtcNow.AddMinutes(_opciones.ReservaMinutos);
            Venta venta;

            var estrategia = _context.Database.CreateExecutionStrategy();

            try
            {
                venta = await estrategia.ExecuteAsync(async () =>
                {
                    await using var trx = await _context.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);

                    // UPDATE condicional: PostgreSQL bloquea la fila y evalúa el
                    // stock en el mismo comando. Sin ventana de carrera.
                    foreach (var linea in lineas.OrderBy(l => l.ProductoId))
                    {
                        var filas = await _context.Database.ExecuteSqlInterpolatedAsync($@"
                            UPDATE ""Productos""
                               SET ""Stock"" = ""Stock"" - {linea.Cantidad},
                                   ""FechaActualizacion"" = {DateTime.UtcNow}
                             WHERE ""Id"" = {linea.ProductoId}
                               AND ""Activo"" = TRUE
                               AND ""Stock"" >= {linea.Cantidad}", ct);

                        if (filas != 1)
                            throw new StockInsuficienteException(linea.Nombre, linea.Cantidad);
                    }

                    var nueva = new Venta
                    {
                        ClienteId = cliente.Id,
                        MetodoPagoId = metodoPago.Id,
                        Total = total,
                        Estado = EstadoVenta.Pendiente,
                        ClaveIdempotencia = claveIdempotencia,
                        FechaExpiracionReserva = expiracion,
                        ProveedorPago = proveedor.Nombre,
                        FechaVenta = DateTime.UtcNow,
                        FechaCreacion = DateTime.UtcNow,
                        Activo = true
                    };
                    _context.Ventas.Add(nueva);
                    await _context.SaveChangesAsync(ct);

                    foreach (var linea in lineas)
                    {
                        _context.DetalleVentas.Add(new DetalleVenta
                        {
                            VentaId = nueva.Id,
                            ProductoId = linea.ProductoId,
                            Cantidad = linea.Cantidad,
                            PrecioUnitario = linea.Precio,               // precio de la base
                            Subtotal = linea.Precio * linea.Cantidad,
                            Activo = true,
                            FechaCreacion = DateTime.UtcNow
                        });

                        _context.MovimientosInventario.Add(new MovimientoInventario
                        {
                            ProductoId = linea.ProductoId,
                            Cantidad = linea.Cantidad,
                            TipoMovimiento = "Salida",
                            Motivo = "Reserva por checkout",
                            ReferenciaId = nueva.Id,
                            FechaCreacion = DateTime.UtcNow,
                            Activo = true
                        });
                    }

                    _context.TransaccionesPago.Add(new TransaccionPago
                    {
                        VentaId = nueva.Id,
                        Proveedor = proveedor.Nombre,
                        Estado = EstadoTransaccionPago.Creada,
                        Monto = total,
                        Moneda = "USD",
                        ClaveIdempotencia = claveIdempotencia,
                        NumeroIntento = 1,
                        FechaCreacion = DateTime.UtcNow,
                        Activo = true
                    });

                    await _context.SaveChangesAsync(ct);
                    await trx.CommitAsync(ct);
                    return nueva;
                });
            }
            catch (StockInsuficienteException ex)
            {
                await _auditoria.RegistrarAsync(
                    AccionAuditoria.StockInsuficiente, ResultadoAuditoria.Fallo, "Producto", null, ex.Message);
                return ResultadoIniciarPago.Falla(ex.Message);
            }
            catch (DbUpdateException ex) when (EsViolacionDeUnicidad(ex))
            {
                // Carrera de doble clic: el índice único de la base ganó. Se
                // recupera la venta que sí se creó en lugar de duplicar el pedido.
                _logger.LogWarning(ex, "Doble envio detectado por indice unico de idempotencia");

                var recuperada = await _context.Ventas
                    .AsNoTracking()
                    .FirstOrDefaultAsync(v => v.ClaveIdempotencia == claveIdempotencia, ct);

                if (recuperada != null)
                    return new ResultadoIniciarPago
                    {
                        Exito = true,
                        VentaId = recuperada.Id,
                        Mensaje = "Recuperamos tu pedido; no se genero una compra duplicada."
                    };

                return ResultadoIniciarPago.Falla("No se pudo registrar el pedido. Intenta nuevamente.");
            }

            await _auditoria.RegistrarAsync(
                AccionAuditoria.VentaCreada, ResultadoAuditoria.Exito, "Venta", venta.Id.ToString(),
                $"Venta pendiente por {total:F2} USD con {lineas.Count} lineas, proveedor {proveedor.Nombre}.");

            // ── 2.6 Orden en la pasarela (fuera de la transacción) ────────
            // La llamada de red va DESPUÉS del commit: nunca se mantiene abierta
            // una transacción de base de datos esperando a un tercero.
            var creacion = await proveedor.CrearOrdenAsync(
                total, venta.Id.ToString(), claveIdempotencia, urlRetorno, urlCancelacion, ct);

            var transaccion = await _context.TransaccionesPago
                .FirstAsync(t => t.VentaId == venta.Id && t.ClaveIdempotencia == claveIdempotencia, ct);

            if (!creacion.Exito)
            {
                transaccion.Estado = EstadoTransaccionPago.Error;
                transaccion.MensajeError = Recortar(creacion.Error, 500);
                await _context.SaveChangesAsync(ct);

                // El pedido no puede quedarse reteniendo stock por un fallo del proveedor.
                await MarcarYLiberarAsync(venta.Id, EstadoVenta.Fallida,
                    "La pasarela no pudo iniciar el pago.", ct);

                await _auditoria.RegistrarAsync(
                    AccionAuditoria.PagoIniciado, ResultadoAuditoria.Fallo, "Venta", venta.Id.ToString(),
                    $"Proveedor {proveedor.Nombre} no creo la orden: {creacion.Error}");

                return ResultadoIniciarPago.Falla(
                    creacion.Error ?? "No fue posible iniciar el pago. Tu stock fue liberado.");
            }

            transaccion.ReferenciaExterna = creacion.ReferenciaExterna;
            transaccion.Resultado = Recortar(creacion.UrlAprobacion, 500);
            await _context.SaveChangesAsync(ct);

            await _auditoria.RegistrarAsync(
                AccionAuditoria.PagoIniciado, ResultadoAuditoria.Exito, "Venta", venta.Id.ToString(),
                $"Orden {creacion.ReferenciaExterna} abierta en {proveedor.Nombre} por {total:F2} USD.");

            return new ResultadoIniciarPago
            {
                Exito = true,
                VentaId = venta.Id,
                UrlAprobacion = creacion.UrlAprobacion,
                Mensaje = "Pedido creado. Completa el pago en la pasarela."
            };
        }

        // ═════════════════════════════════════════════════════════════════
        //  3. CONFIRMAR / CAPTURAR
        // ═════════════════════════════════════════════════════════════════
        public async Task<ResultadoConfirmarPago> ConfirmarPagoAsync(
            string userId, int ventaId, string? referenciaExternaProveedor, CancellationToken ct = default)
        {
            var venta = await _context.Ventas
                .Include(v => v.Cliente)
                .Include(v => v.Transacciones)
                .FirstOrDefaultAsync(v => v.Id == ventaId, ct);

            if (venta == null)
                return new ResultadoConfirmarPago { Exito = false, Error = "El pedido no existe." };

            // Autorización a nivel de dato: nadie confirma el pedido de otro.
            if (venta.Cliente?.ApplicationUserId != userId)
            {
                await _auditoria.RegistrarAsync(
                    AccionAuditoria.AccesoDenegado, ResultadoAuditoria.Denegado, "Venta", ventaId.ToString(),
                    "Intento de confirmar un pedido ajeno.");
                return new ResultadoConfirmarPago { Exito = false, Error = "No tienes acceso a este pedido." };
            }

            // Idempotencia de la captura: ya pagada → éxito sin volver a cobrar.
            if (venta.Estado == EstadoVenta.Pagada)
                return new ResultadoConfirmarPago
                {
                    Exito = true,
                    YaEstabaPagada = true,
                    VentaId = venta.Id,
                    Mensaje = "Este pedido ya estaba pagado. No se realizo un segundo cobro."
                };

            if (venta.Estado != EstadoVenta.Pendiente)
                return new ResultadoConfirmarPago
                {
                    Exito = false,
                    VentaId = venta.Id,
                    Error = $"El pedido esta en estado {venta.Estado} y ya no admite pago."
                };

            if (venta.FechaExpiracionReserva.HasValue && venta.FechaExpiracionReserva < DateTime.UtcNow)
            {
                await MarcarYLiberarAsync(venta.Id, EstadoVenta.Expirada, "La reserva de stock vencio.", ct);
                await _auditoria.RegistrarAsync(
                    AccionAuditoria.VentaExpirada, ResultadoAuditoria.Fallo, "Venta", venta.Id.ToString(),
                    "Reserva vencida antes de completar el pago.");
                return new ResultadoConfirmarPago
                {
                    Exito = false,
                    VentaId = venta.Id,
                    Error = "La reserva de tu pedido vencio y el stock fue liberado. Vuelve a intentarlo."
                };
            }

            var transaccion = venta.Transacciones?
                .Where(t => t.Estado == EstadoTransaccionPago.Creada)
                .OrderByDescending(t => t.Id)
                .FirstOrDefault();

            if (transaccion == null)
                return new ResultadoConfirmarPago
                {
                    Exito = false,
                    VentaId = venta.Id,
                    Error = "No hay un intento de pago abierto para este pedido."
                };

            var intentos = venta.Transacciones?.Count ?? 1;
            if (intentos > _opciones.MaxIntentosPorVenta)
                return new ResultadoConfirmarPago
                {
                    Exito = false,
                    VentaId = venta.Id,
                    Error = "Se alcanzo el numero maximo de intentos de pago para este pedido."
                };

            var proveedor = _proveedores.FirstOrDefault(
                p => string.Equals(p.Nombre, transaccion.Proveedor, StringComparison.OrdinalIgnoreCase));

            if (proveedor == null)
                return new ResultadoConfirmarPago
                {
                    Exito = false,
                    VentaId = venta.Id,
                    Error = "El proveedor de pago del pedido ya no esta configurado."
                };

            // La referencia que devuelve la pasarela debe coincidir con la
            // registrada al crear la orden: evita capturar una orden ajena.
            var referencia = transaccion.ReferenciaExterna;
            if (!string.IsNullOrWhiteSpace(referenciaExternaProveedor) &&
                !string.Equals(referencia, referenciaExternaProveedor, StringComparison.Ordinal))
            {
                await _auditoria.RegistrarAsync(
                    AccionAuditoria.PagoRechazado, ResultadoAuditoria.Denegado, "Venta", venta.Id.ToString(),
                    "La referencia devuelta por la pasarela no coincide con la registrada.");
                return new ResultadoConfirmarPago
                {
                    Exito = false,
                    VentaId = venta.Id,
                    Error = "La referencia de pago no corresponde a este pedido."
                };
            }

            if (string.IsNullOrWhiteSpace(referencia))
                return new ResultadoConfirmarPago
                {
                    Exito = false,
                    VentaId = venta.Id,
                    Error = "El intento de pago no tiene referencia en la pasarela."
                };

            var captura = await proveedor.CapturarAsync(
                referencia, venta.Total, transaccion.ClaveIdempotencia, ct);

            if (!captura.Aprobado)
            {
                transaccion.Estado = EstadoTransaccionPago.Rechazada;
                transaccion.MensajeError = Recortar(captura.Error, 500);
                await _context.SaveChangesAsync(ct);

                await _auditoria.RegistrarAsync(
                    AccionAuditoria.PagoRechazado, ResultadoAuditoria.Fallo, "Venta", venta.Id.ToString(),
                    $"Proveedor {proveedor.Nombre} rechazo el cobro: {captura.Error}");

                // El pedido sigue Pendiente: el cliente puede reintentar con otro
                // medio mientras la reserva no venza.
                return new ResultadoConfirmarPago
                {
                    Exito = false,
                    VentaId = venta.Id,
                    Error = captura.Error ?? "El pago fue rechazado por la pasarela."
                };
            }

            // Verificación de importe: nunca se da por pagado un monto menor.
            if (Math.Abs(captura.MontoCapturado - venta.Total) > 0.01m)
            {
                transaccion.Estado = EstadoTransaccionPago.Error;
                transaccion.MensajeError = Recortar(
                    $"Monto capturado {captura.MontoCapturado:F2} distinto del total {venta.Total:F2}.", 500);
                await _context.SaveChangesAsync(ct);

                await _auditoria.RegistrarAsync(
                    AccionAuditoria.PagoRechazado, ResultadoAuditoria.Fallo, "Venta", venta.Id.ToString(),
                    $"Discrepancia de importe: capturado {captura.MontoCapturado:F2}, esperado {venta.Total:F2}.");

                return new ResultadoConfirmarPago
                {
                    Exito = false,
                    VentaId = venta.Id,
                    Error = "El monto cobrado no coincide con el total del pedido. Contacta a soporte."
                };
            }

            // Transición Pendiente → Pagada con UPDATE condicional: si otra
            // petición ya la cerró, filas = 0 y no se cobra ni se marca dos veces.
            var ahora = DateTime.UtcNow;
            var filasVenta = await _context.Database.ExecuteSqlInterpolatedAsync($@"
                UPDATE ""Ventas""
                   SET ""Estado"" = 'Pagada',
                       ""FechaPago"" = {ahora},
                       ""MontoPagado"" = {captura.MontoCapturado},
                       ""ProveedorPago"" = {proveedor.Nombre},
                       ""FechaActualizacion"" = {ahora},
                       ""MotivoEstado"" = NULL
                 WHERE ""Id"" = {venta.Id}
                   AND ""Estado"" = 'Pendiente'", ct);

            if (filasVenta != 1)
            {
                // Otra petición concurrente ganó la carrera.
                return new ResultadoConfirmarPago
                {
                    Exito = true,
                    YaEstabaPagada = true,
                    VentaId = venta.Id,
                    Mensaje = "Este pedido ya habia sido confirmado."
                };
            }

            transaccion.Estado = EstadoTransaccionPago.Aprobada;
            transaccion.FechaAprobacion = ahora;
            transaccion.Resultado = Recortar(captura.Mensaje, 500);
            transaccion.MensajeError = null;
            await _context.SaveChangesAsync(ct);

            await _auditoria.RegistrarAsync(
                AccionAuditoria.PagoAprobado, ResultadoAuditoria.Exito, "Venta", venta.Id.ToString(),
                $"Cobro aprobado por {captura.MontoCapturado:F2} {captura.Moneda} en {proveedor.Nombre}.");

            return new ResultadoConfirmarPago
            {
                Exito = true,
                VentaId = venta.Id,
                Mensaje = "Pago confirmado. Tu compra fue registrada."
            };
        }

        // ═════════════════════════════════════════════════════════════════
        //  4. CANCELAR
        // ═════════════════════════════════════════════════════════════════
        public async Task<ResultadoOperacionCheckout> CancelarAsync(
            string userId, int ventaId, string motivo, CancellationToken ct = default)
        {
            var venta = await _context.Ventas
                .Include(v => v.Cliente)
                .Include(v => v.Transacciones)
                .FirstOrDefaultAsync(v => v.Id == ventaId, ct);

            if (venta == null)
                return ResultadoOperacionCheckout.Falla("El pedido no existe.");

            if (venta.Cliente?.ApplicationUserId != userId)
            {
                await _auditoria.RegistrarAsync(
                    AccionAuditoria.AccesoDenegado, ResultadoAuditoria.Denegado, "Venta", ventaId.ToString(),
                    "Intento de cancelar un pedido ajeno.");
                return ResultadoOperacionCheckout.Falla("No tienes acceso a este pedido.");
            }

            if (venta.Estado == EstadoVenta.Pagada)
                return ResultadoOperacionCheckout.Falla(
                    "El pedido ya fue pagado; solicita un reembolso en lugar de cancelarlo.");

            if (venta.Estado != EstadoVenta.Pendiente)
                return ResultadoOperacionCheckout.Ok($"El pedido ya estaba en estado {venta.Estado}.");

            var liberado = await MarcarYLiberarAsync(venta.Id, EstadoVenta.Cancelada, motivo, ct);
            if (!liberado)
                return ResultadoOperacionCheckout.Falla("El pedido cambio de estado mientras se cancelaba.");

            // Se avisa a la pasarela; su respuesta no bloquea la liberación local.
            var transaccion = venta.Transacciones?
                .Where(t => t.Estado == EstadoTransaccionPago.Creada)
                .OrderByDescending(t => t.Id)
                .FirstOrDefault();

            if (transaccion != null)
            {
                var proveedor = _proveedores.FirstOrDefault(
                    p => string.Equals(p.Nombre, transaccion.Proveedor, StringComparison.OrdinalIgnoreCase));

                if (proveedor != null && !string.IsNullOrWhiteSpace(transaccion.ReferenciaExterna))
                {
                    try { await proveedor.CancelarAsync(transaccion.ReferenciaExterna, ct); }
                    catch (Exception ex) { _logger.LogWarning(ex, "No se pudo notificar la cancelacion al proveedor"); }
                }

                transaccion.Estado = EstadoTransaccionPago.Cancelada;
                transaccion.Resultado = Recortar(motivo, 500);
                await _context.SaveChangesAsync(ct);
            }

            await _auditoria.RegistrarAsync(
                AccionAuditoria.PagoCancelado, ResultadoAuditoria.Exito, "Venta", venta.Id.ToString(),
                $"Pedido cancelado y stock devuelto. Motivo: {motivo}");

            return ResultadoOperacionCheckout.Ok("Tu pedido fue cancelado y el stock quedo liberado.");
        }

        // ═════════════════════════════════════════════════════════════════
        //  5. EXPIRACIÓN DE RESERVAS
        // ═════════════════════════════════════════════════════════════════
        public async Task<int> ExpirarReservasVencidasAsync(CancellationToken ct = default)
        {
            var vencidas = await _context.Ventas
                .Where(v => v.Estado == EstadoVenta.Pendiente &&
                            v.FechaExpiracionReserva != null &&
                            v.FechaExpiracionReserva < DateTime.UtcNow)
                .Select(v => v.Id)
                .Take(200)
                .ToListAsync(ct);

            var expiradas = 0;
            foreach (var id in vencidas)
            {
                if (await MarcarYLiberarAsync(id, EstadoVenta.Expirada, "Reserva vencida sin pago.", ct))
                {
                    expiradas++;
                    await _auditoria.RegistrarAsync(
                        AccionAuditoria.VentaExpirada, ResultadoAuditoria.Exito, "Venta", id.ToString(),
                        "Reserva expirada automaticamente; stock devuelto al inventario.");
                }
            }

            return expiradas;
        }

        // ═════════════════════════════════════════════════════════════════
        //  Helpers
        // ═════════════════════════════════════════════════════════════════

        /// <summary>
        /// Cambia el estado de una venta pendiente y devuelve su stock, todo en
        /// una sola transacción.
        ///
        /// La doble liberación es imposible: el UPDATE exige
        /// <c>"StockLiberado" = FALSE</c>, así que solo la primera llamada
        /// concurrente encuentra la fila y reintegra unidades.
        /// </summary>
        private async Task<bool> MarcarYLiberarAsync(
            int ventaId, EstadoVenta nuevoEstado, string motivo, CancellationToken ct)
        {
            var estrategia = _context.Database.CreateExecutionStrategy();

            return await estrategia.ExecuteAsync(async () =>
            {
                await using var trx = await _context.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);

                var ahora = DateTime.UtcNow;
                var estadoTexto = nuevoEstado.ToString();

                var filas = await _context.Database.ExecuteSqlInterpolatedAsync($@"
                    UPDATE ""Ventas""
                       SET ""Estado"" = {estadoTexto},
                           ""MotivoEstado"" = {Recortar(motivo, 300)},
                           ""StockLiberado"" = TRUE,
                           ""FechaActualizacion"" = {ahora}
                     WHERE ""Id"" = {ventaId}
                       AND ""Estado"" = 'Pendiente'
                       AND ""StockLiberado"" = FALSE", ct);

                if (filas != 1)
                {
                    await trx.RollbackAsync(ct);
                    return false;
                }

                var detalles = await _context.DetalleVentas
                    .AsNoTracking()
                    .Where(d => d.VentaId == ventaId)
                    .Select(d => new { d.ProductoId, d.Cantidad })
                    .OrderBy(d => d.ProductoId)
                    .ToListAsync(ct);

                foreach (var detalle in detalles)
                {
                    await _context.Database.ExecuteSqlInterpolatedAsync($@"
                        UPDATE ""Productos""
                           SET ""Stock"" = ""Stock"" + {detalle.Cantidad},
                               ""FechaActualizacion"" = {ahora}
                         WHERE ""Id"" = {detalle.ProductoId}", ct);

                    _context.MovimientosInventario.Add(new MovimientoInventario
                    {
                        ProductoId = detalle.ProductoId,
                        Cantidad = detalle.Cantidad,
                        TipoMovimiento = "Entrada",
                        Motivo = $"Devolucion por venta {nuevoEstado}",
                        ReferenciaId = ventaId,
                        FechaCreacion = ahora,
                        Activo = true
                    });
                }

                await _context.SaveChangesAsync(ct);
                await trx.CommitAsync(ct);
                return true;
            });
        }

        private static bool EsViolacionDeUnicidad(DbUpdateException ex)
            => ex.InnerException is Npgsql.PostgresException pg && pg.SqlState == "23505";

        private static string? Recortar(string? texto, int max)
        {
            if (string.IsNullOrEmpty(texto)) return texto;
            return texto.Length <= max ? texto : texto.Substring(0, max);
        }
    }

    /// <summary>Se lanza dentro de la transacción para abortar la reserva completa.</summary>
    public class StockInsuficienteException : Exception
    {
        public StockInsuficienteException(string producto, int solicitado)
            : base($"Stock insuficiente para '{producto}' (solicitaste {solicitado}). Otro cliente pudo haberlo comprado primero.")
        {
        }
    }
}
