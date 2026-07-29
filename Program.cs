using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using TechStoreMVC.Data;
using TechStoreMVC.Models;
using TechStoreMVC.Services;
using TechStoreMVC.Services.Pagos;

var builder = WebApplication.CreateBuilder(args);

// ── Secretos de Docker Swarm ───────────────────────────────────────────────
// Cada archivo de /run/secrets se convierte en una clave de configuracion.
// El separador "__" mapea a la jerarquia: un secreto llamado
// "Payments__PayPal__ClientSecret" alimenta Payments:PayPal:ClientSecret.
if (Directory.Exists(ConfiguracionSecretos.RutaSecretosDocker))
{
    builder.Configuration.AddKeyPerFile(ConfiguracionSecretos.RutaSecretosDocker, optional: true);
}

// ── Kestrel: timeout HTTP extendido ───────────────────────────────────────
builder.WebHost.ConfigureKestrel(options =>
{
    options.Limits.KeepAliveTimeout    = TimeSpan.FromHours(2);
    options.Limits.RequestHeadersTimeout = TimeSpan.FromMinutes(5);
});

// ── Servicios MVC ──────────────────────────────────────────────────────────
builder.Services.AddControllersWithViews();

// ── Opciones fuertemente tipadas ───────────────────────────────────────────
builder.Services.Configure<SmtpOptions>(builder.Configuration.GetSection(SmtpOptions.Section));
builder.Services.Configure<PayPalOptions>(builder.Configuration.GetSection(PayPalOptions.Section));
builder.Services.Configure<PayPhoneOptions>(builder.Configuration.GetSection(PayPhoneOptions.Section));
builder.Services.Configure<PaymentsOptions>(builder.Configuration.GetSection(PaymentsOptions.Section));
builder.Services.Configure<OllamaOptions>(builder.Configuration.GetSection(OllamaOptions.Section));
builder.Services.Configure<AuditOptions>(builder.Configuration.GetSection(AuditOptions.Section));

// ── Servicios de dominio ───────────────────────────────────────────────────
builder.Services.AddScoped<TechStoreMVC.Services.IReporteService, TechStoreMVC.Services.ReporteService>();
builder.Services.AddScoped<IAuditService, AuditService>();
builder.Services.AddScoped<ICheckoutService, CheckoutService>();
builder.Services.AddScoped<IMfaService, MfaService>();
builder.Services.AddScoped<IEmailSender, SmtpEmailSender>();
builder.Services.AddScoped<IOllamaService, OllamaService>();

// Proveedores de pago: el checkout los consume como coleccion, de modo que
// agregar uno nuevo solo requiere registrarlo aqui.
builder.Services.AddScoped<IProveedorPago, PayPalProveedorPago>();
builder.Services.AddScoped<IProveedorPago, PayPhoneProveedorPago>();
builder.Services.AddScoped<IProveedorPago, SimuladaProveedorPago>();

// Libera el stock de las reservas vencidas.
builder.Services.AddHostedService<ExpiracionReservasHostedService>();

// ── Clientes HTTP con timeout acotado ──────────────────────────────────────
var ollamaTimeout = builder.Configuration.GetValue<int?>("Ollama:TimeoutSeconds") ?? 30;

builder.Services.AddHttpClient("paypal", c =>
{
    c.BaseAddress = new Uri(builder.Configuration["Payments:PayPal:BaseUrl"]
                            ?? "https://api-m.sandbox.paypal.com");
    c.Timeout = TimeSpan.FromSeconds(30);
});

builder.Services.AddHttpClient("payphone", c =>
{
    c.BaseAddress = new Uri(builder.Configuration["Payments:PayPhone:BaseUrl"]
                            ?? "https://pay.payphonetodoesposible.com");
    c.Timeout = TimeSpan.FromSeconds(30);
});

builder.Services.AddHttpClient("ollama", c =>
{
    c.BaseAddress = new Uri(builder.Configuration["Ollama:BaseUrl"] ?? "http://localhost:11434");
    c.Timeout = TimeSpan.FromSeconds(ollamaTimeout);
});

builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromMinutes(30);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
});
builder.Services.AddHttpContextAccessor();

// ── DbContext con PostgreSQL ───────────────────────────────────────────────
var cadenaConexion = ConfiguracionSecretos.ResolverCadenaConexion(builder.Configuration);

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(cadenaConexion, npgsql =>
    {
        // Reintentos: imprescindible cuando la base es otro contenedor del stack.
        npgsql.EnableRetryOnFailure(maxRetryCount: 5, maxRetryDelay: TimeSpan.FromSeconds(10), null);
    }));

// ── ASP.NET Core Identity ──────────────────────────────────────────────────
var exigirCorreoConfirmado = builder.Configuration.GetValue("Identity:RequireConfirmedAccount", true);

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
    options.SignIn.RequireConfirmedAccount = exigirCorreoConfirmado;

    // Bloqueo por fuerza bruta
    options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(10);
    options.Lockout.MaxFailedAccessAttempts = 5;
    options.Lockout.AllowedForNewUsers = true;

    // El segundo factor lo valida nuestro proveedor sobre el secreto cifrado.
    options.Tokens.AuthenticatorTokenProvider = ProtectedAuthenticatorTokenProvider.NombreProveedor;
})
.AddEntityFrameworkStores<AppDbContext>()
.AddDefaultTokenProviders()
.AddTokenProvider<ProtectedAuthenticatorTokenProvider>(ProtectedAuthenticatorTokenProvider.NombreProveedor);

// ── Cookies de autenticación ───────────────────────────────────────────────
builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath        = "/Account/Login";
    options.AccessDeniedPath = "/Account/AccesoDenegado";
    options.ExpireTimeSpan   = TimeSpan.FromHours(8);
    options.SlidingExpiration = true;
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
});

// ── Data Protection ────────────────────────────────────────────────────────
// El anillo de llaves cifra el secreto TOTP y las cookies. Vive en un volumen
// dedicado: si se pierde, los segundos factores deben reinscribirse.
var rutaLlaves = builder.Configuration["DataProtection:KeysPath"];
if (string.IsNullOrWhiteSpace(rutaLlaves))
{
    rutaLlaves = Path.Combine(builder.Environment.ContentRootPath, "App_Data", "data-protection-keys");
}
Directory.CreateDirectory(rutaLlaves);

builder.Services
    .AddDataProtection()
    .PersistKeysToFileSystem(new DirectoryInfo(rutaLlaves))
    .SetApplicationName("TechStoreMVC");

// ── Google Authentication ──────────────────────────────────────────────────
// Solo se registra si hay credenciales reales: no se dejan valores de ejemplo
// incrustados en el codigo.
var googleClientId = builder.Configuration["Authentication:Google:ClientId"];
var googleClientSecret = builder.Configuration["Authentication:Google:ClientSecret"];

if (!string.IsNullOrWhiteSpace(googleClientId) && !string.IsNullOrWhiteSpace(googleClientSecret))
{
    builder.Services.AddAuthentication()
        .AddGoogle(options =>
        {
            options.ClientId = googleClientId;
            options.ClientSecret = googleClientSecret;
            options.CorrelationCookie.SecurePolicy = CookieSecurePolicy.Always;
            options.CorrelationCookie.SameSite = SameSiteMode.None;
        });
}

// ── Health checks ──────────────────────────────────────────────────────────
builder.Services.AddHealthChecks()
    .AddDbContextCheck<AppDbContext>(
        name: "postgres",
        failureStatus: HealthStatus.Unhealthy,
        tags: new[] { "ready" });

var app = builder.Build();

app.Logger.LogInformation(
    "Conexion a PostgreSQL: {Cadena}", ConfiguracionSecretos.Enmascarar(cadenaConexion));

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

// En contenedor la terminacion TLS la hace el proxy del stack; forzar la
// redireccion dentro del contenedor rompe los health checks del enrutador.
if (!app.Environment.IsDevelopment() ||
    !builder.Configuration.GetValue("Hosting:DisableHttpsRedirection", false))
{
    app.UseHttpsRedirection();
}

app.UseStaticFiles();
app.UseRouting();

app.UseSession();

app.UseAuthentication();   // ← debe ir ANTES de UseAuthorization
app.UseAuthorization();

app.MapStaticAssets();

// Sondas para Docker / Swarm: "live" responde apenas el proceso esta arriba,
// "ready" ademas comprueba PostgreSQL.
app.MapHealthChecks("/health/live", new HealthCheckOptions
{
    Predicate = _ => false
}).AllowAnonymous();

app.MapHealthChecks("/health/ready", new HealthCheckOptions
{
    Predicate = check => check.Tags.Contains("ready")
}).AllowAnonymous();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

// ── Migraciones y seed inicial ─────────────────────────────────────────────
using (var scope = app.Services.CreateScope())
{
    try
    {
        if (builder.Configuration.GetValue("Database:MigrateOnStartup", false))
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var retries = 5;
            while (retries > 0)
            {
                try
                {
                    await db.Database.MigrateAsync();
                    app.Logger.LogInformation("Migraciones aplicadas al arrancar.");
                    break;
                }
                catch (Exception ex)
                {
                    retries--;
                    if (retries == 0) throw;
                    app.Logger.LogWarning(ex, $"Error de conexión a la BD, reintentando en 3s... ({retries} intentos restantes)");
                    await Task.Delay(3000);
                }
            }
        }

        if (builder.Configuration.GetValue("Database:SeedOnStartup", true))
        {
            await IdentitySeeder.SeedAsync(scope.ServiceProvider);
            app.Logger.LogInformation("IdentitySeeder ejecutado con éxito.");
        }
        else
        {
            app.Logger.LogInformation("Omitiendo IdentitySeeder (Database:SeedOnStartup = false).");
        }
    }
    catch (Exception ex)
    {
        var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();
        logger.LogError(ex, "Error al ejecutar IdentitySeeder");
    }
}

app.Run();

/// <summary>Expuesto para permitir pruebas de integracion con WebApplicationFactory.</summary>
public partial class Program { }
