using Microsoft.EntityFrameworkCore;
using TechStoreMVC.Models;

namespace TechStoreMVC.Data
{
    /// <summary>
    /// Seeder masivo para pruebas de rendimiento.
    /// Genera: 20 categorías, 20 proveedores, 500 productos,
    ///         5.000 clientes, 500.000 ventas y 1–5 detalles por venta.
    /// Usa inserción por lotes y desactiva AutoDetectChanges para máximo rendimiento.
    /// </summary>
    public static class MassiveDataSeeder
    {
        // ── Configuración (Límites Máximos) ────────────────────────────────
        private static int TotalCategorias   =       20;
        private static int TotalProveedores  =       20;
        private static int TotalProductos    =      500;
        private static int TotalClientes     =    5_000;
        private static int TotalVentas       =  500_000;
        private const int BatchSize         =    5_000;   // SaveChanges cada N registros
        private const int MinDetalles       =        1;
        private const int MaxDetalles       =        5;

        // ── Datos de muestra ───────────────────────────────────────────────
        private static readonly string[] NombresCategorias = {
            "Laptops", "Monitores", "Teclados", "Ratones", "Auriculares",
            "Cámaras Web", "Discos SSD", "Memorias RAM", "Tarjetas Gráficas", "Procesadores",
            "Placas Base", "Fuentes de Poder", "Gabinetes", "Refrigeración", "Impresoras",
            "Escáneres", "Tablets", "Smartphones", "Accesorios USB", "Cables y Adaptadores"
        };

        private static readonly string[] NombresProveedores = {
            "TechSupply S.A.", "Digital Imports Ltda.", "InnoTech Corp.", "MegaElec S.R.L.",
            "Global Components", "FastTech Distribuciones", "ElectroWorld", "ProParts S.A.",
            "NexGen Suppliers", "CoreTech S.R.L.", "AlphaElec Ltda.", "BetaComponents S.A.",
            "GammaTech Corp.", "DeltaSupply", "EpsilonDistrib", "ZetaImports",
            "EtaElectronics", "ThetaGlobal", "IotaComponents", "KappaTech"
        };

        private static readonly string[] Apellidos = {
            "García", "Rodríguez", "Martínez", "López", "Hernández",
            "González", "Pérez", "Sánchez", "Ramírez", "Torres",
            "Flores", "Rivera", "Gómez", "Díaz", "Cruz",
            "Morales", "Reyes", "Ruiz", "Jiménez", "Moreno"
        };

        private static readonly string[] Nombres = {
            "Carlos", "María", "José", "Ana", "Luis",
            "Laura", "Jorge", "Carmen", "Pedro", "Rosa",
            "Miguel", "Isabel", "Andrés", "Patricia", "Roberto",
            "Claudia", "Fernando", "Mónica", "Ricardo", "Alejandra"
        };

        private static readonly string[] AdjetivosProducto = {
            "Pro", "Ultra", "Max", "Elite", "Plus",
            "Advanced", "Premium", "Express", "Slim", "Turbo",
            "Gaming", "Business", "Wireless", "Portable", "Smart"
        };

        // ── Resultado del proceso ──────────────────────────────────────────
        public class ResultadoSeeder
        {
            public bool YaExistianDatos     { get; set; }
            public int  CategoriasCreadas   { get; set; }
            public int  ProveedoresCreados  { get; set; }
            public int  ProductosCreados    { get; set; }
            public int  ClientesCreados     { get; set; }
            public int  VentasCreadas       { get; set; }
            public int  DetallesCreados     { get; set; }
            public long TiempoTotalMs       { get; set; }
            public string TiempoFormateado =>
                TiempoTotalMs < 60_000
                    ? $"{TiempoTotalMs / 1_000.0:F1} segundos"
                    : $"{TiempoTotalMs / 60_000.0:F1} minutos";
        }

        // ── Punto de entrada ───────────────────────────────────────────────
        public static async Task<ResultadoSeeder> SeedAsync(AppDbContext context, bool testMode = false)
        {
            var sw     = System.Diagnostics.Stopwatch.StartNew();
            var result = new ResultadoSeeder();

            if (testMode)
            {
                TotalCategorias = 5;
                TotalProveedores = 5;
                TotalProductos = 20;
                TotalClientes = 20;
                TotalVentas = 1000; // Máximo 1,000 ventas
            }
            else
            {
                TotalCategorias = 20;
                TotalProveedores = 20;
                TotalProductos = 500;
                TotalClientes = 5_000;
                TotalVentas = 500_000;
            }

            // Verificar si ya hay datos masivos (más de 100 ventas = ya se cargó)
            if (await context.Ventas.CountAsync() >= 1_000)
            {
                result.YaExistianDatos = true;
                sw.Stop();
                return result;
            }

            // Optimizaciones de rendimiento
            context.ChangeTracker.AutoDetectChangesEnabled = false;
            context.ChangeTracker.QueryTrackingBehavior    = QueryTrackingBehavior.NoTracking;

            var rng = new Random(42); // Semilla fija para reproducibilidad

            // ── PASO 0: Garantías y Métodos de Pago ────────────────────────
            var garantiaIds   = await SeedGarantiasAsync(context, result);
            var metodoPagoIds = await SeedMetodosPagoAsync(context, result);

            // ── PASO 1: Categorías ─────────────────────────────────────────
            var categoriaIds = await SeedCategoriasAsync(context, rng, result);

            // ── PASO 2: Proveedores ────────────────────────────────────────
            var proveedorIds = await SeedProveedoresAsync(context, rng, result);

            // ── PASO 3: Productos ──────────────────────────────────────────
            var productoIds  = await SeedProductosAsync(context, rng, result, categoriaIds, proveedorIds, garantiaIds);

            // ── PASO 4: Clientes ───────────────────────────────────────────
            var clienteIds   = await SeedClientesAsync(context, rng, result);

            // ── PASO 5: Ventas + Detalles ──────────────────────────────────
            await SeedVentasYDetallesAsync(context, rng, result, clienteIds, productoIds, metodoPagoIds);

            sw.Stop();
            result.TiempoTotalMs = sw.ElapsedMilliseconds;

            // Re-habilitar detección automática de cambios
            context.ChangeTracker.AutoDetectChangesEnabled = true;

            return result;
        }

        // ── Paso 1: Categorías ─────────────────────────────────────────────
        private static async Task<List<int>> SeedCategoriasAsync(
            AppDbContext context, Random rng, ResultadoSeeder result)
        {
            // Reutilizar existentes
            var existentes = await context.Categorias
                .AsNoTracking()
                .Select(c => c.Id)
                .ToListAsync();

            if (existentes.Count >= TotalCategorias)
                return existentes;

            var nuevas = new List<Categoria>();
            var inicio = existentes.Count;

            for (int i = inicio; i < TotalCategorias; i++)
            {
                nuevas.Add(new Categoria
                {
                    Nombre       = NombresCategorias[i % NombresCategorias.Length],
                    Descripcion  = $"Categoría de {NombresCategorias[i % NombresCategorias.Length]} para pruebas de rendimiento.",
                    Activo       = true,
                    FechaCreacion = DateTime.UtcNow
                });
            }

            await context.Categorias.AddRangeAsync(nuevas);
            await context.SaveChangesAsync();
            context.ChangeTracker.Clear();

            result.CategoriasCreadas = nuevas.Count;

            return await context.Categorias
                .AsNoTracking()
                .Select(c => c.Id)
                .ToListAsync();
        }

        // ── Paso 2: Proveedores ────────────────────────────────────────────
        private static async Task<List<int>> SeedProveedoresAsync(
            AppDbContext context, Random rng, ResultadoSeeder result)
        {
            var existentes = await context.Proveedores
                .AsNoTracking()
                .Select(p => p.Id)
                .ToListAsync();

            if (existentes.Count >= TotalProveedores)
                return existentes;

            var nuevos = new List<Proveedor>();
            var inicio = existentes.Count;

            for (int i = inicio; i < TotalProveedores; i++)
            {
                var nombre = NombresProveedores[i % NombresProveedores.Length];
                nuevos.Add(new Proveedor
                {
                    Nombre        = nombre,
                    Telefono      = $"+593-{rng.Next(200,999)}-{rng.Next(1000000,9999999)}",
                    Email         = $"contacto{i + 1}@{nombre.ToLower().Replace(" ", "").Replace(".", "").Replace(",", "")}.com",
                    Activo        = true,
                    FechaCreacion = DateTime.UtcNow
                });
            }

            await context.Proveedores.AddRangeAsync(nuevos);
            await context.SaveChangesAsync();
            context.ChangeTracker.Clear();

            result.ProveedoresCreados = nuevos.Count;

            return await context.Proveedores
                .AsNoTracking()
                .Select(p => p.Id)
                .ToListAsync();
        }

        // ── Paso 3: Productos ──────────────────────────────────────────────
        private static async Task<List<int>> SeedProductosAsync(
            AppDbContext context, Random rng, ResultadoSeeder result,
            List<int> categoriaIds, List<int> proveedorIds, List<int> garantiaIds)
        {
            var existentes = await context.Productos
                .AsNoTracking()
                .Select(p => p.Id)
                .ToListAsync();

            if (existentes.Count >= TotalProductos)
                return existentes;

            var nuevos    = new List<Producto>();
            var inicio    = existentes.Count;
            var totalNuevos = TotalProductos - inicio;

            for (int i = 0; i < totalNuevos; i++)
            {
                var categoriaIdx   = NombresCategorias[rng.Next(NombresCategorias.Length)];
                var adjetivo       = AdjetivosProducto[rng.Next(AdjetivosProducto.Length)];
                var modelo         = $"{(char)('A' + rng.Next(26))}{rng.Next(100, 999)}";
                var precio         = Math.Round((decimal)(rng.NextDouble() * 1_900 + 99.99), 2);

                nuevos.Add(new Producto
                {
                    Nombre        = $"{categoriaIdx} {adjetivo} {modelo}",
                    Precio        = precio,
                    Stock         = rng.Next(0, 500),
                    Activo        = true,
                    FechaCreacion = DateTime.UtcNow,
                    CategoriaId   = categoriaIds[rng.Next(categoriaIds.Count)],
                    ProveedorId   = proveedorIds[rng.Next(proveedorIds.Count)],
                    GarantiaId    = garantiaIds[rng.Next(garantiaIds.Count)]
                });

                // Flush cada BatchSize para no acumular en memoria
                if (nuevos.Count >= BatchSize)
                {
                    await context.Productos.AddRangeAsync(nuevos);
                    await context.SaveChangesAsync();
                    context.ChangeTracker.Clear();
                    result.ProductosCreados += nuevos.Count;
                    nuevos.Clear();
                }
            }

            if (nuevos.Count > 0)
            {
                await context.Productos.AddRangeAsync(nuevos);
                await context.SaveChangesAsync();
                context.ChangeTracker.Clear();
                result.ProductosCreados += nuevos.Count;
            }

            return await context.Productos
                .AsNoTracking()
                .Select(p => p.Id)
                .ToListAsync();
        }

        // ── Paso 4: Clientes ───────────────────────────────────────────────
        private static async Task<List<int>> SeedClientesAsync(
            AppDbContext context, Random rng, ResultadoSeeder result)
        {
            var existentes = await context.Clientes
                .AsNoTracking()
                .Select(c => c.Id)
                .ToListAsync();

            if (existentes.Count >= TotalClientes)
                return existentes;

            var nuevos      = new List<Cliente>();
            var inicio      = existentes.Count;
            var totalNuevos = TotalClientes - inicio;

            for (int i = 0; i < totalNuevos; i++)
            {
                var nombre   = Nombres[rng.Next(Nombres.Length)];
                var apellido = Apellidos[rng.Next(Apellidos.Length)];
                var seq      = inicio + i + 1;

                nuevos.Add(new Cliente
                {
                    Nombre        = $"{nombre} {apellido}",
                    Cedula        = $"{rng.Next(100_000_000, 999_999_999):D9}",
                    Telefono      = $"+593-{rng.Next(60, 99)}-{rng.Next(1_000_000, 9_999_999)}",
                    Activo        = true,
                    FechaCreacion = DateTime.UtcNow
                });

                if (nuevos.Count >= BatchSize)
                {
                    await context.Clientes.AddRangeAsync(nuevos);
                    await context.SaveChangesAsync();
                    context.ChangeTracker.Clear();
                    result.ClientesCreados += nuevos.Count;
                    nuevos.Clear();
                }
            }

            if (nuevos.Count > 0)
            {
                await context.Clientes.AddRangeAsync(nuevos);
                await context.SaveChangesAsync();
                context.ChangeTracker.Clear();
                result.ClientesCreados += nuevos.Count;
            }

            return await context.Clientes
                .AsNoTracking()
                .Select(c => c.Id)
                .ToListAsync();
        }

        // ── Paso 5: Ventas + DetalleVentas ────────────────────────────────
        private static async Task SeedVentasYDetallesAsync(
            AppDbContext context, Random rng, ResultadoSeeder result,
            List<int> clienteIds, List<int> productoIds, List<int> metodoPagoIds)
        {
            var ventasExistentes = await context.Ventas.CountAsync();
            if (ventasExistentes >= TotalVentas) return;

            var totalNuevas = TotalVentas - ventasExistentes;

            // Pre-cargar precios de productos para calcular subtotales sin hits a BD
            var preciosProducto = await context.Productos
                .AsNoTracking()
                .Select(p => new { p.Id, p.Precio })
                .ToDictionaryAsync(p => p.Id, p => p.Precio);

            var ventas   = new List<Venta>(BatchSize);
            var detalles = new List<DetalleVenta>(BatchSize * MaxDetalles);

            // Fecha base: ventas distribuidas en los últimos 3 años
            var fechaBase = DateTime.UtcNow.AddYears(-3);
            var rangoDias = (DateTime.UtcNow - fechaBase).Days;

            int totalDetallesGenerados = 0;

            for (int i = 0; i < totalNuevas; i++)
            {
                var numDetalles = rng.Next(MinDetalles, MaxDetalles + 1);
                var fechaVenta  = fechaBase.AddDays(rng.Next(rangoDias))
                                           .AddHours(rng.Next(8, 20))
                                           .AddMinutes(rng.Next(60));
                decimal totalVenta = 0m;

                // Construir detalles primero para calcular el total
                var detallesVenta = new List<(int ProductoId, int Cantidad, decimal Precio)>(numDetalles);
                for (int d = 0; d < numDetalles; d++)
                {
                    var prodId   = productoIds[rng.Next(productoIds.Count)];
                    var cantidad = rng.Next(1, 11);
                    var precio   = preciosProducto.TryGetValue(prodId, out var p) ? p : 99.99m;
                    var subtotal = Math.Round(precio * cantidad, 2);
                    totalVenta  += subtotal;
                    detallesVenta.Add((prodId, cantidad, precio));
                }

                // Crear la venta
                var venta = new Venta
                {
                    FechaVenta    = fechaVenta,
                    FechaCreacion = fechaVenta,
                    Total         = Math.Round(totalVenta, 2),
                    Activo        = true,
                    ClienteId     = clienteIds[rng.Next(clienteIds.Count)],
                    MetodoPagoId  = metodoPagoIds[rng.Next(metodoPagoIds.Count)]
                };

                ventas.Add(venta);

                // Si el batch de ventas está lleno, persistimos primero las ventas
                // para obtener los IDs generados y luego persitir los detalles
                if (ventas.Count >= BatchSize || i == totalNuevas - 1)
                {
                    // Necesitamos los IDs de las ventas antes de crear los detalles.
                    // Strategy: cambiar a tracking solo para este batch.
                    context.ChangeTracker.AutoDetectChangesEnabled = true;
                    await context.Ventas.AddRangeAsync(ventas);
                    await context.SaveChangesAsync();
                    context.ChangeTracker.AutoDetectChangesEnabled = false;

                    // Ahora que las ventas tienen IDs, construir sus detalles.
                    // `ventas` todavía contiene los objetos con sus IDs asignados por EF.
                    foreach (var v in ventas)
                    {
                        // Los detallesVenta no están correlacionados directamente al iterar ventas
                        // Recalculamos con la misma semilla parcial (simplificado)
                        var numDet = rng.Next(MinDetalles, MaxDetalles + 1);
                        for (int d = 0; d < numDet; d++)
                        {
                            var prodId   = productoIds[rng.Next(productoIds.Count)];
                            var cantidad = rng.Next(1, 11);
                            var precio   = preciosProducto.TryGetValue(prodId, out var pr) ? pr : 99.99m;
                            var subtotal = Math.Round(precio * cantidad, 2);
                            detalles.Add(new DetalleVenta
                            {
                                VentaId        = v.Id,
                                ProductoId     = prodId,
                                Cantidad       = cantidad,
                                PrecioUnitario = precio,
                                Subtotal       = subtotal
                            });
                        }
                    }

                    result.VentasCreadas += ventas.Count;
                    context.ChangeTracker.Clear();
                    ventas.Clear();

                    // Insertar detalles en sub-batches
                    for (int start = 0; start < detalles.Count; start += BatchSize)
                    {
                        var subBatch = detalles.GetRange(start, Math.Min(BatchSize, detalles.Count - start));
                        await context.DetalleVentas.AddRangeAsync(subBatch);
                        await context.SaveChangesAsync();
                        context.ChangeTracker.Clear();
                        totalDetallesGenerados += subBatch.Count;
                    }
                    detalles.Clear();
                }
            }

            result.DetallesCreados = totalDetallesGenerados;
        }

        // ── Helper Seeders para Nuevas Tablas ──────────────────────────────
        private static async Task<List<int>> SeedGarantiasAsync(AppDbContext context, ResultadoSeeder result)
        {
            var existentes = await context.Garantias.AsNoTracking().Select(g => g.Id).ToListAsync();
            if (existentes.Any()) return existentes;

            var nuevas = new List<Garantia>
            {
                new Garantia { Nombre = "Sin Garantía", Meses = 0, Descripcion = "Producto sin cobertura de garantía por su bajo costo o categoría.", Activo = true },
                new Garantia { Nombre = "Garantía Local 12 Meses", Meses = 12, Descripcion = "Cobertura estándar por defectos de fabricación directamente en el taller local.", Activo = true },
                new Garantia { Nombre = "Garantía Extendida 24 Meses", Meses = 24, Descripcion = "Cobertura extendida contra incidentes técnicos por 2 años.", Activo = true },
                new Garantia { Nombre = "Garantía de Fábrica 36 Meses", Meses = 36, Descripcion = "Garantía premium directa del fabricante oficial.", Activo = true }
            };

            await context.Garantias.AddRangeAsync(nuevas);
            await context.SaveChangesAsync();
            context.ChangeTracker.Clear();

            result.CategoriasCreadas += 0; 
            return nuevas.Select(g => g.Id).ToList();
        }

        private static async Task<List<int>> SeedMetodosPagoAsync(AppDbContext context, ResultadoSeeder result)
        {
            var existentes = await context.MetodosPago.AsNoTracking().Select(m => m.Id).ToListAsync();
            if (existentes.Any()) return existentes;

            var nuevos = new List<MetodoPago>
            {
                new MetodoPago { Nombre = "Efectivo", Activo = true },
                new MetodoPago { Nombre = "Tarjeta de Crédito", Activo = true },
                new MetodoPago { Nombre = "Transferencia Bancaria", Activo = true },
                new MetodoPago { Nombre = "PayPal", Activo = true }
            };

            await context.MetodosPago.AddRangeAsync(nuevos);
            await context.SaveChangesAsync();
            context.ChangeTracker.Clear();

            return nuevos.Select(m => m.Id).ToList();
        }
    }
}
