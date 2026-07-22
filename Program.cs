using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.DataProtection;
using TechStoreMVC.Data;
using TechStoreMVC.Models;

var builder = WebApplication.CreateBuilder(args);

// ── Kestrel: timeout extendido para operaciones masivas (ej. seeder 500k) ─
builder.WebHost.ConfigureKestrel(options =>
{
    options.Limits.KeepAliveTimeout    = TimeSpan.FromHours(2);
    options.Limits.RequestHeadersTimeout = TimeSpan.FromMinutes(5);
});

// ── Servicios MVC ──────────────────────────────────────────────────────────
builder.Services.AddControllersWithViews();

// ── Registrar Servicios Personalizados ─────────────────────────────────────
builder.Services.AddScoped<TechStoreMVC.Services.IReporteService, TechStoreMVC.Services.ReporteService>();
builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromMinutes(30);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
});
builder.Services.AddHttpContextAccessor();

// ── DbContext con PostgreSQL ───────────────────────────────────────────────
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("DefaultConnection")));

// ── ASP.NET Core Identity ──────────────────────────────────────────────────
builder.Services.AddIdentity<ApplicationUser, IdentityRole>(options =>
{
    // Contraseña
    options.Password.RequireDigit           = true;
    options.Password.RequiredLength         = 8;
    options.Password.RequireUppercase       = true;
    options.Password.RequireLowercase       = true;
    options.Password.RequireNonAlphanumeric = true;

    // Cuenta
    options.User.RequireUniqueEmail = true;
    options.SignIn.RequireConfirmedAccount = false;
})
.AddEntityFrameworkStores<AppDbContext>()
.AddDefaultTokenProviders();

// ── Cookies de autenticación ───────────────────────────────────────────────
builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath        = "/Account/Login";
    options.AccessDeniedPath = "/Account/AccesoDenegado";
    options.ExpireTimeSpan   = TimeSpan.FromHours(8);
    options.SlidingExpiration = true;
});

// ── Data Protection ────────────────────────────────────────────────────────
builder.Services
    .AddDataProtection()
    .PersistKeysToFileSystem(new DirectoryInfo("/home/data-protection-keys"))
    .SetApplicationName("TechStoreMVC");

// ── Google Authentication ──────────────────────────────────────────────────
builder.Services.AddAuthentication()
    .AddGoogle(options =>
    {
        options.ClientId = builder.Configuration["Authentication:Google:ClientId"] ?? "example-client-id";
        options.ClientSecret = builder.Configuration["Authentication:Google:ClientSecret"] ?? "example-client-secret";
        options.CorrelationCookie.SecurePolicy = CookieSecurePolicy.Always;
        options.CorrelationCookie.SameSite = SameSiteMode.None;
    });

var app = builder.Build();

// ── Pipeline HTTP ──────────────────────────────────────────────────────────
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

var forwardedHeadersOptions = new ForwardedHeadersOptions
{
    ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto
};
forwardedHeadersOptions.KnownIPNetworks.Clear();
forwardedHeadersOptions.KnownProxies.Clear();
app.UseForwardedHeaders(forwardedHeadersOptions);

app.UseHttpsRedirection();
app.UseRouting();

app.UseSession();

app.UseAuthentication();   // ← debe ir ANTES de UseAuthorization
app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

// ── Seed de roles y usuarios iniciales ────────────────────────────────────
using (var scope = app.Services.CreateScope())
{
    try
    {
        await IdentitySeeder.SeedAsync(scope.ServiceProvider);
    }
    catch (Exception ex)
    {
        var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();
        logger.LogError(ex, "Error al ejecutar IdentitySeeder");
    }
}

// ── Soporte para ejecución de Seeder Masivo desde CLI ──────────────────────
if (args.Contains("--seed-massive"))
{
    Console.WriteLine("=== INICIANDO SEEDER MASIVO (500,000 VENTAS) ===");
    using (var scope = app.Services.CreateScope())
    {
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        try
        {
            // Forzar a limpiar ventas existentes si hay menos de 1000, o podemos resetear
            // Para asegurar que se ejecute sin trabas
            var resultado = await MassiveDataSeeder.SeedAsync(context);
            Console.WriteLine("=== SEEDER MASIVO FINALIZADO ===");
            Console.WriteLine($"Ya existían datos: {resultado.YaExistianDatos}");
            Console.WriteLine($"Categorías creadas: {resultado.CategoriasCreadas}");
            Console.WriteLine($"Proveedores creados: {resultado.ProveedoresCreados}");
            Console.WriteLine($"Productos creados: {resultado.ProductosCreados}");
            Console.WriteLine($"Clientes creados: {resultado.ClientesCreados}");
            Console.WriteLine($"Ventas creadas: {resultado.VentasCreadas}");
            Console.WriteLine($"Detalles creados: {resultado.DetallesCreados}");
            Console.WriteLine($"Tiempo total: {resultado.TiempoFormateado}");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[ERROR] Falló el seeder: {ex.Message}");
            Console.WriteLine(ex.StackTrace);
        }
    }
    return;
}

app.Run();