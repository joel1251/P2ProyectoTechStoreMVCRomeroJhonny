using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TechStoreMVC.Models;

namespace TechStoreMVC.Data
{
    public static class IdentitySeeder
    {
        private const string CedulaClientePrueba = "0900000001";

        public static async Task SeedAsync(IServiceProvider serviceProvider)
        {
            var roleManager = serviceProvider.GetRequiredService<RoleManager<IdentityRole>>();
            var userManager = serviceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var context = serviceProvider.GetRequiredService<AppDbContext>();

            // ── 1. Crear roles ──────────────────────────────────────────────
            string[] roles = { "Administrador", "Supervisor", "Vendedor", "Cliente", "Consulta" };
            foreach (var rol in roles)
            {
                if (!await roleManager.RoleExistsAsync(rol))
                    await roleManager.CreateAsync(new IdentityRole(rol));
            }

            // ── 2. Usuarios iniciales ───────────────────────────────────────
            var usuariosIniciales = new[]
            {
                new { Email = "admin@techstore.com",    Password = "Admin@1234",    Rol = "Administrador", Nombre = "Administrador TechStore" },
                new { Email = "vendedor@techstore.com", Password = "Vendedor@1234", Rol = "Vendedor",      Nombre = "Vendedor TechStore"      },
                new { Email = "cliente@techstore.com",  Password = "Cliente@1234",  Rol = "Cliente",       Nombre = "Cliente TechStore"        },
            };

            foreach (var u in usuariosIniciales)
            {
                var existente = await userManager.FindByEmailAsync(u.Email);
                if (existente == null)
                {
                    var appUser = new ApplicationUser
                    {
                        UserName = u.Email,
                        Email = u.Email,
                        NombreCompleto = u.Nombre,
                        EmailConfirmed = true
                    };
                    var resultado = await userManager.CreateAsync(appUser, u.Password);
                    if (resultado.Succeeded)
                    {
                        await userManager.AddToRoleAsync(appUser, u.Rol);
                        existente = appUser;
                    }
                }

                if (existente != null)
                {
                    if (!await userManager.IsInRoleAsync(existente, u.Rol))
                    {
                        var asignacionRol = await userManager.AddToRoleAsync(existente, u.Rol);
                        if (!asignacionRol.Succeeded)
                        {
                            var errores = string.Join(", ", asignacionRol.Errors.Select(e => e.Description));
                            throw new InvalidOperationException(
                                $"No se pudo asignar el rol {u.Rol} a {u.Email}: {errores}");
                        }
                    }

                    if (u.Rol == "Cliente")
                    {
                        await VincularClientePruebaAsync(context, existente);
                    }
                }
            }

            // ── 3. Auto-curación de registros existentes (Garantias, MetodosPago y DetalleVentas) ──
            
            // Garantía por defecto si no existe
            var garantiaDefecto = await context.Garantias.IgnoreQueryFilters().FirstOrDefaultAsync();
            if (garantiaDefecto == null)
            {
                garantiaDefecto = new Garantia { Nombre = "Garantía Estándar 12 Meses", Meses = 12, Descripcion = "Garantía por defecto para auto-curación de la base de datos.", Activo = true };
                context.Garantias.Add(garantiaDefecto);
                await context.SaveChangesAsync();
            }

            // Método de pago por defecto si no existe
            var metodoDefecto = await context.MetodosPago.IgnoreQueryFilters().FirstOrDefaultAsync();
            if (metodoDefecto == null)
            {
                metodoDefecto = new MetodoPago { Nombre = "Efectivo", Activo = true };
                context.MetodosPago.Add(metodoDefecto);
                await context.SaveChangesAsync();
            }

            // Actualizar productos existentes sin GarantiaId
            var productosSinGarantia = await context.Productos.IgnoreQueryFilters().Where(p => p.GarantiaId == null || p.GarantiaId == 0).ToListAsync();
            if (productosSinGarantia.Any())
            {
                foreach (var p in productosSinGarantia)
                {
                    p.GarantiaId = garantiaDefecto.Id;
                }
                await context.SaveChangesAsync();
            }

            // Actualizar ventas existentes sin MetodoPagoId
            var ventasSinMetodo = await context.Ventas.IgnoreQueryFilters().Where(v => v.MetodoPagoId == null || v.MetodoPagoId == 0).ToListAsync();
            if (ventasSinMetodo.Any())
            {
                foreach (var v in ventasSinMetodo)
                {
                    v.MetodoPagoId = metodoDefecto.Id;
                }
                await context.SaveChangesAsync();
            }

            // Actualizar DetalleVentas existentes para poner Activo = true
            var detallesInactivos = await context.DetalleVentas.IgnoreQueryFilters().Where(d => !d.Activo).ToListAsync();
            if (detallesInactivos.Any())
            {
                foreach (var d in detallesInactivos)
                {
                    d.Activo = true;
                }
                await context.SaveChangesAsync();
            }
        }

        private static async Task VincularClientePruebaAsync(
            AppDbContext context,
            ApplicationUser usuarioCliente)
        {
            var perfilesExistentes = await context.Clientes
                .IgnoreQueryFilters()
                .Where(c => c.ApplicationUserId == usuarioCliente.Id)
                .Take(2)
                .ToListAsync();

            if (perfilesExistentes.Count > 1)
            {
                throw new InvalidOperationException(
                    $"El usuario {usuarioCliente.Email} tiene mas de un perfil Cliente.");
            }

            if (perfilesExistentes.Count == 1)
            {
                if (!perfilesExistentes[0].Activo)
                {
                    throw new InvalidOperationException(
                        $"El perfil Cliente de {usuarioCliente.Email} esta inactivo.");
                }

                return;
            }

            var clientesReservados = await context.Clientes
                .IgnoreQueryFilters()
                .Where(c => c.Cedula == CedulaClientePrueba)
                .Take(2)
                .ToListAsync();

            if (clientesReservados.Count == 0)
            {
                var nuevoCliente = new Cliente
                {
                    Nombre = "Cliente de Prueba",
                    Cedula = CedulaClientePrueba,
                    Telefono = "0999999999",
                    Activo = true,
                    ApplicationUserId = usuarioCliente.Id
                };
                context.Clientes.Add(nuevoCliente);
                await context.SaveChangesAsync();
                return;
            }

            if (clientesReservados.Count > 1)
            {
                throw new InvalidOperationException(
                    $"Se esperaba un unico Cliente con cedula {CedulaClientePrueba}, " +
                    $"pero se encontraron {clientesReservados.Count}.");
            }

            var clienteReservado = clientesReservados[0];
            if (!clienteReservado.Activo)
            {
                throw new InvalidOperationException(
                    $"El Cliente reservado con cedula {CedulaClientePrueba} esta inactivo.");
            }

            if (!string.IsNullOrEmpty(clienteReservado.ApplicationUserId) &&
                clienteReservado.ApplicationUserId != usuarioCliente.Id)
            {
                throw new InvalidOperationException(
                    $"El Cliente reservado con cedula {CedulaClientePrueba} ya esta vinculado " +
                    "a otro usuario Identity.");
            }

            clienteReservado.ApplicationUserId = usuarioCliente.Id;
            await context.SaveChangesAsync();
        }
    }
}
