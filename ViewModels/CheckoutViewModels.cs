using TechStoreMVC.Models;

namespace TechStoreMVC.ViewModels
{
    /// <summary>Una línea del resumen, ya revalorizada contra la base de datos.</summary>
    public class LineaCheckout
    {
        public int ProductoId { get; set; }
        public string NombreProducto { get; set; } = string.Empty;
        public int Cantidad { get; set; }

        /// <summary>Precio que el navegador traía en la sesión (solo informativo).</summary>
        public decimal PrecioEnCarrito { get; set; }

        /// <summary>Precio autoritativo leído de la base en este instante.</summary>
        public decimal PrecioActual { get; set; }

        public decimal Subtotal => PrecioActual * Cantidad;

        public int StockDisponible { get; set; }

        public bool PrecioCambio => PrecioEnCarrito != PrecioActual;
        public bool StockInsuficiente => Cantidad > StockDisponible;
        public bool ProductoNoDisponible { get; set; }
    }

    /// <summary>
    /// Resumen del checkout construido SIN escribir nada en la base. Es lo que
    /// consume la vista GET /Carrito/Checkout.
    /// </summary>
    public class ResumenCheckoutViewModel
    {
        public List<LineaCheckout> Lineas { get; set; } = new();

        public decimal Total => Lineas.Where(l => !l.ProductoNoDisponible).Sum(l => l.Subtotal);
        public int TotalItems => Lineas.Where(l => !l.ProductoNoDisponible).Sum(l => l.Cantidad);

        public bool HayCambiosDePrecio => Lineas.Any(l => l.PrecioCambio);
        public bool HayProblemasDeStock => Lineas.Any(l => l.StockInsuficiente || l.ProductoNoDisponible);
        public bool SePuedeComprar => Lineas.Count > 0 && !HayProblemasDeStock;

        /// <summary>Clave de idempotencia emitida para este formulario.</summary>
        public string ClaveIdempotencia { get; set; } = string.Empty;

        public Cliente? Cliente { get; set; }

        public List<MetodoPago> MetodosPago { get; set; } = new();

        public List<ProveedorDisponibleViewModel> Proveedores { get; set; } = new();

        /// <summary>Venta pendiente previa del mismo usuario, si la hay.</summary>
        public Venta? VentaPendiente { get; set; }
    }

    public class ProveedorDisponibleViewModel
    {
        public string Nombre { get; set; } = string.Empty;
        public string Descripcion { get; set; } = string.Empty;
        public bool Disponible { get; set; }
        public string? MotivoNoDisponible { get; set; }
    }

    /// <summary>Resultado de arrancar un pago.</summary>
    public class ResultadoIniciarPago
    {
        public bool Exito { get; set; }

        /// <summary>True cuando la clave de idempotencia ya había sido cobrada.</summary>
        public bool YaPagada { get; set; }

        public int? VentaId { get; set; }
        public string? UrlAprobacion { get; set; }
        public string? Mensaje { get; set; }
        public string? Error { get; set; }
        public List<string> Advertencias { get; set; } = new();

        public static ResultadoIniciarPago Falla(string error, IEnumerable<string>? advertencias = null)
            => new() { Exito = false, Error = error, Advertencias = advertencias?.ToList() ?? new() };
    }

    /// <summary>Resultado de confirmar / capturar un pago.</summary>
    public class ResultadoConfirmarPago
    {
        public bool Exito { get; set; }
        public bool YaEstabaPagada { get; set; }
        public int? VentaId { get; set; }
        public string? Mensaje { get; set; }
        public string? Error { get; set; }
    }

    public class ResultadoOperacionCheckout
    {
        public bool Exito { get; set; }
        public string? Mensaje { get; set; }
        public string? Error { get; set; }

        public static ResultadoOperacionCheckout Ok(string mensaje) => new() { Exito = true, Mensaje = mensaje };
        public static ResultadoOperacionCheckout Falla(string error) => new() { Exito = false, Error = error };
    }
}
