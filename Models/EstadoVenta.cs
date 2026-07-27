namespace TechStoreMVC.Models
{
    /// <summary>
    /// Ciclo de vida de una venta. Se persiste como texto para que la evidencia
    /// en base de datos sea legible durante la defensa del proyecto.
    ///
    /// Pendiente ──(pago aprobado)──► Pagada
    ///     │                            └──(reembolso)──► Reembolsada
    ///     ├──(usuario cancela)──────► Cancelada
    ///     ├──(proveedor rechaza)────► Fallida
    ///     └──(vence la reserva)─────► Expirada
    ///
    /// Solo <see cref="Pendiente"/> mantiene stock reservado. Los estados
    /// Cancelada / Fallida / Expirada devuelven el stock al inventario.
    /// </summary>
    public enum EstadoVenta
    {
        Pendiente = 0,
        Pagada = 1,
        Cancelada = 2,
        Fallida = 3,
        Expirada = 4,
        Reembolsada = 5
    }

    /// <summary>Estado de un intento individual de pago contra un proveedor.</summary>
    public enum EstadoTransaccionPago
    {
        Creada = 0,
        Aprobada = 1,
        Rechazada = 2,
        Cancelada = 3,
        Error = 4,
        Expirada = 5
    }

    /// <summary>Proveedores de pago soportados.</summary>
    public static class ProveedorPago
    {
        public const string PayPal = "PayPal";
        public const string PayPhone = "PayPhone";
        public const string Simulada = "Simulada";

        public static readonly string[] Todos = { PayPal, PayPhone, Simulada };

        public static bool EsValido(string? nombre) =>
            !string.IsNullOrWhiteSpace(nombre) &&
            Todos.Contains(nombre, StringComparer.OrdinalIgnoreCase);
    }
}
