# TechStoreMVC

## Descripción general
**TechStoreMVC** es una aplicación web multiplataforma desarrollada en ASP.NET Core MVC (.NET 10) que opera como un sistema transaccional integrado (ERP/POS simplificado) para la gestión integral de una tienda de productos tecnológicos. El sistema administra eficientemente catálogos de inventario, perfiles de clientes corporativos/personales y el histórico masivo de ventas de la tienda, conectándose de forma robusta a una base de datos PostgreSQL utilizando Entity Framework Core bajo un enfoque Code-First.

## Idea de negocio
El sistema **TechStore** se orienta a solucionar los cuellos de botella operativos en comercios medianos que expenden tecnología. Funciona bajo un flujo donde el catálogo está organizado por `Categorías`, y cada `Producto` proviene de un `Proveedor` oficial y tiene vinculada una política de `Garantía`. Las `Ventas` realizadas por caja se asocian a un `Cliente` e indican un `Método de Pago` específico, permitiendo un reporte financiero exacto del negocio.

## Problema que resuelve
1. **Pérdida de Trazabilidad de Garantías:** Automatiza el seguimiento asociando tiempos de cobertura directos a los productos adquiridos.
2. **Inconsistencias en Auditoría de Caja:** Vincula cada venta con un método de pago validado, mejorando la contabilidad.
3. **Pérdida de Historial por Borrados:** Utiliza un mecanismo estricto de borrado lógico para que los registros contables no se corrompan si un producto o cliente es desactivado.
4. **Degradación de Rendimiento ante Altos Volúmenes:** Garantiza una operatividad fluida ante históricos de facturación inmensos (>500,000 registros) implementando paginación directamente en el motor de PostgreSQL.

## Objetivos del sistema
- Desarrollar una base de datos normalizada con integridad referencial robusta para el esquema del comercio.
- Asegurar la protección de endpoints y funciones gerenciales implementando Autenticación y Autorización basada en Roles (RBAC) mediante ASP.NET Core Identity.
- Implementar un interceptor de base de datos (`AppDbContext`) para aplicar auditoría de fechas (Creación/Actualización) y eliminación lógica (Soft-Delete) de forma transparente.
- Asegurar el procesamiento asíncrono y paginado de información mediante LINQ (Skip, Take) para prevenir sobrecarga de memoria RAM.
- Orquestar la aplicación a través de contenedores Docker para un despliegue y portabilidad inmediatos.

## Novedades de la Integración Final
- **Base de Datos PostgreSQL**: Transición completa a PostgreSQL en todos los entornos (Desarrollo e Integración), asegurando compatibilidad con las funciones de migración y auditoría.
- **Seguridad Avanzada (MFA y SMTP)**: Implementación de autenticación de dos factores (TOTP) y envío de correos electrónicos transaccionales usando SMTP local para recuperación de cuentas.
- **Asistente Comercial Inteligente (Ollama)**: Integración con IA generativa local (modelo `qwen2.5:0.5b` o compatible). Capaz de crear fichas de producto optimizadas para SEO en base a los datos vivos de Entity Framework.

---


## Mapeo de Requisitos de la Rúbrica

El proyecto ha sido diseñado para cumplir estrictamente con los lineamientos técnicos del informe de laboratorio. A continuación se presenta la matriz de validación de requisitos:

| Requisito de Rúbrica | Implementación en TechStoreMVC | Ubicación de Código Principal |
| :--- | :--- | :--- |
| **1. Arquitectura MVC** | Implementación nativa separando Vistas (Razor), Controladores HTTP y Modelos EF. | Carpetas `/Controllers`, `/Models`, `/Views` |
| **2. Base de Datos Relacional** | Integración con PostgreSQL mediante Npgsql. | `appsettings.json`, `Program.cs` |
| **3. Entidades y Diagrama ER** | Diseño de 9 tablas de negocio normalizadas (Categorías, Productos, Ventas, Inventario, etc.). | Carpeta `/Models` |
| **4. Autenticación de Usuarios** | Sistema de registro y login con `SignInManager` y hash seguro de contraseñas. | `AccountController.cs` |
| **5. Roles y Permisos (RBAC)** | Perfiles principales: Administrador, Supervisor, Vendedor, Cliente y Consulta. Controlado por atributos. | `[Authorize(Roles="...")]` en Controllers |
| **6. Módulos CRUD** | 7 módulos funcionales completos que integran llaves foráneas. | Carpeta `/Controllers` |
| **7. Eliminación Lógica (Soft Delete)** | Implementación de propiedad `Activo` en interfaces base, interceptada globalmente. | `AppDbContext.cs`, `ISoftDeletable.cs` |
| **8. Auditoría de Tiempos** | Inyección automática de `FechaCreacion` y `FechaActualizacion`. | `AppDbContext.ApplyAuditingAndSoftDelete` |
| **9. Paginación y Filtrado** | Operadores LINQ `Skip()` y `Take()` con delegación a PostgreSQL. | `VentasController.cs` |
| **10. Consultas LINQ Avanzadas** | Agrupaciones (GroupBy) y promedios asíncronos para métricas. | `ReporteService.cs` |
| **11. Volumen de Datos (1M)** | Carga oficial reproducible de 1,000,000 registros de negocio. | `Tools/Seed/seed_db.py`, PostgreSQL |
| **12. Dockerización** | Sistema contenedorizado garantizando portabilidad multiplataforma. | `Dockerfile`, `docker-compose.yml` |

---

## Arquitectura de la solución

### Estructura del proyecto
La organización de las carpetas respeta los estándares de escalabilidad de ASP.NET Core:

```text
TechStoreMVC/
├── Controllers/         # Lógica de enrutamiento (VentasController, AccountController, etc.)
├── Data/                # Persistencia (AppDbContext, IdentitySeeder)
├── Migrations/          # Código autogenerado para versionamiento de esquema en PostgreSQL
├── Models/              # Entidades POCO (Producto, Cliente, ApplicationUser)
├── Services/            # Lógica computacional desacoplada (ReporteService)
├── Tools/Seed/          # Seeder masivo oficial para PostgreSQL
├── ViewModels/          # Objetos de transferencia de datos (LoginViewModel, RegisterViewModel)
├── Views/               # Capa de presentación (Archivos .cshtml agrupados por controlador)
├── appsettings.json     # Archivo central de configuración y cadenas de conexión
├── Program.cs           # Pipeline HTTP e Inyección de Dependencias
├── Dockerfile           # Instrucciones de compilación del contenedor
└── docker-compose.yml   # Orquestación de red y base de datos PostgreSQL
```

### Models
Las clases C# encapsulan las validaciones de datos (Data Annotations) e interfaces unificadas. 
**Fragmento representativo (`Producto.cs`):**
```csharp
public class Producto : IAuditable, ISoftDeletable
{
    public int Id { get; set; }

    [Required(ErrorMessage = "El nombre del producto es obligatorio")]
    [StringLength(100)]
    public string Nombre { get; set; } = null!;

    [Required, Range(0.01, 99999.99)]
    public decimal Precio { get; set; }

    public bool Activo { get; set; } = true;

    // Relaciones de Navegación EF Core
    public int CategoriaId { get; set; }
    public Categoria? Categoria { get; set; }
}
```

### Data
El núcleo `AppDbContext` sobreescribe el comportamiento estándar de Entity Framework para interceptar los cambios y garantizar el borrado lógico y la zona horaria UTC exigida por PostgreSQL.

### Controllers
Coordinan el flujo HTTP y limitan los accesos utilizando etiquetas de seguridad. 
**Fragmento representativo (`VentasController.cs`):**
```csharp
[Authorize(Roles = "Administrador,Vendedor")]
public class VentasController : Controller
{
    private readonly AppDbContext _context;
    
    // Inyección de dependencias
    public VentasController(AppDbContext context) { _context = context; }

    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Administrador")] // Solo el administrador puede borrar lógicamente
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var venta = await _context.Ventas.FindAsync(id);
        if (venta != null) {
            _context.Ventas.Remove(venta); // AppDbContext lo convertirá a Soft Delete
            await _context.SaveChangesAsync();
        }
        return RedirectToAction(nameof(Index));
    }
}
```

### Views
Capa de presentación renderizada mediante **Razor** (`.cshtml`). Integran directivas `@model` para enlazar datos fuertemente tipados, `Tag Helpers` para formularios dinámicos y clases de Bootstrap 5 para el diseño.

### Services
`ReporteService.cs` aísla las sentencias de agregación LINQ para no engrosar los controladores y cumplir con el principio de responsabilidad única (SRP).

### ViewModels
Para aislar la interfaz de la base de datos, se utilizan clases intermedias. Por ejemplo, `RegisterViewModel.cs` captura explícitamente `Email`, `NombreCompleto`, y `Password` junto con sus expresiones regulares (Regex) para validación de fuerza de contraseña en el cliente y servidor.

### Migrations
Carpeta autogenerada por EF Core CLI (`dotnet ef migrations add`). Mantiene sincronizada la arquitectura de C# con las instrucciones DDL en PostgreSQL, posibilitando una recreación íntegra de la base de datos sin tocar la consola de SQL.

### Program.cs
El archivo de arranque. Construye los contenedores de inyección de dependencias (IoC) y monta el pipeline de peticiones.
**Fragmento representativo (`Program.cs`):**
```csharp
// Registrar contexto Npgsql
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("DefaultConnection")));

// Configurar ASP.NET Core Identity
builder.Services.AddIdentity<ApplicationUser, IdentityRole>(options => {
    options.Password.RequireDigit = true;
    options.Password.RequiredLength = 8;
})
.AddEntityFrameworkStores<AppDbContext>();

var app = builder.Build();

app.UseAuthentication();
app.UseAuthorization();
app.MapControllerRoute(name: "default", pattern: "{controller=Home}/{action=Index}/{id?}");
```

### appsettings.json
Repositorio de parametrización del entorno. Contiene la cadena de conexión crítica:
```json
"ConnectionStrings": {
  "DefaultConnection": "Host=localhost;Port=5432;Database=techstoredb;Username=postgres;Password=TU_PASSWORD"
}
```

---

## Tecnologías utilizadas
* **ASP.NET Core MVC** (.NET 10)
* **Entity Framework Core** (ORM con Code-First)
* **PostgreSQL** (Motor Relacional Transaccional)
* **ASP.NET Core Identity** (Motor de Seguridad y Cuentas)
* **Bootstrap** (Diseño y Responsividad Frontend)
* **Docker** (Docker Compose, Virtualización de Servicios)

---

## Base de datos

### Modelo de datos
La base de datos relacional implementa una estructura en Tercera Forma Normal (3FN), garantizando alta integridad referencial a través de claves foráneas. A esto se le suman las 7 tablas de seguridad de ASP.NET Core Identity (Ej: `AspNetUsers`, `AspNetRoles`).

### Entidades
* **Categorias:** Familias y ramas tecnológicas.
* **Productos:** Inventario físico, precio unitario y unidades en existencia.
* **Proveedores:** Abastecedores de marca.
* **Clientes:** Consumidores; vinculados opcionalmente a un usuario de autenticación local.
* **Ventas:** Transacción cabecera asociada al Cliente y el Método de Pago.
* **DetalleVentas:** Segmentación N:M que estipula `PrecioUnitario` congelado y `Subtotal`.
* **Garantias:** Escalafón de coberturas valoradas en meses enteros.
* **MetodosPago:** Opciones financieras operativas (Efectivo, Tarjetas).

### Relaciones entre tablas
- 1 **Categoria** -> N **Productos**
- 1 **Proveedor** -> N **Productos**
- 1 **Garantia** -> N **Productos**
- 1 **Cliente** -> N **Ventas**
- 1 **MetodoPago** -> N **Ventas**
- 1 **Venta** -> N **DetalleVentas**
- 1 **Producto** -> N **DetalleVentas**
- 1 **ApplicationUser** -> 1 **Cliente**

---

## ASP.NET Core Identity

### Login
Se confía la sesión al método `SignInManager.PasswordSignInAsync()`. Evalúa credenciales, resiste ataques de fuerza bruta y cifra la sesión en una cookie HttpOnly sin exponer el token de base de datos a JavaScript.

### Register
El método `/Account/Register` realiza una operación combinada. Emplea `UserManager.CreateAsync()` para crear el usuario logístico en Identity, pero transaccionalmente invoca a `AppDbContext` para crear un perfil en la tabla `Clientes`, asignándole el id de Identity en el campo `ApplicationUserId`.

### Logout
Cierra la sesión destruyendo las credenciales del navegador usando `await _signInManager.SignOutAsync()`.

### Roles
* **Administrador:** Totalidad de accesos (Reportes y Eliminaciones Lógicas).
* **Vendedor:** Perfil cajero. Procesa compras y visualiza facturas de su turno. 
* **Cliente:** Perfil comprador autogenerado que permite navegar por la tienda, administrar su carrito y consultar sus compras.

### Autorización
Se aplica el etiquetado robusto de ASP.NET en controladores o acciones HTTP. Por ejemplo, `[Authorize(Roles = "Administrador")]` bloquea la recarga de páginas exclusivas de gerencia.

### AccessDenied
Definido explícitamente en la configuración de la cookie. Intercepta los intentos de escalado de privilegios y redirige a una URL segura `/Account/AccesoDenegado` para informar la falta de nivel de seguridad (RBAC).

---

## CRUD Implementados

1. **Categorias:** Listado filtrable de clasificaciones de hardware.
2. **Productos:** Panel maestro. Inyecta SelectLists poblados dinámicamente (`ViewBag.CategoriaId`) para atar relaciones M:1.
3. **Proveedores:** Directorio comercial validando Regex de correos.
4. **Clientes:** Portal interactivo demostrando renderizado veloz de 5,000 registros mediante paginación.
5. **Ventas:** Módulo de rendimiento masivo donde conviven asíncronamente 300,000 transacciones de caja oficiales dentro del millón de registros de negocio.
6. **Garantias:** Catálogo restringido de tiempos de cobertura.
7. **MetodosPago:** Administrador de activos financieros de la caja registradora.

---

## Eliminación lógica

Toda desactivación es reversible, proveyendo inmutabilidad al historial.
- **Activo:** Un simple booleano requerido por la interfaz `ISoftDeletable` por defecto en `true`.
- **FechaEliminacion:** Un DateTime opcional que deja una marca de tiempo rastreable si la entidad fue borrada.
- **Soft Delete:** Todo controlador llama a `_context.Remove(entidad)`, pero `AppDbContext.cs` lo transforma:
  ```csharp
  // 2. Interceptar borrado físico y convertirlo en lógico
  if (entry.Entity is ISoftDeletable softDeletable && entry.State == EntityState.Deleted) {
      entry.State = EntityState.Modified;
      softDeletable.Activo = false;
      softDeletable.FechaEliminacion = DateTime.UtcNow;
  }
  ```

---

## Auditoría

Para automatizar la huella de rastreo, cada modelo aplica la interfaz `IAuditable`.
- **FechaCreacion:** Timestamp asignado en la inserción.
- **FechaActualizacion:** Timestamp renovado en cualquier edición.
- **Interceptor de SaveChanges:** 
  **Fragmento representativo (`AppDbContext.cs`):**
  ```csharp
  if (entry.Entity is IAuditable auditable) {
      if (entry.State == EntityState.Added) {
          auditable.FechaCreacion = DateTime.UtcNow;
      } else if (entry.State == EntityState.Modified) {
          auditable.FechaActualizacion = DateTime.UtcNow;
      }
  }
  ```

---

## Paginación

Para navegar por los cientos de miles de registros de `Ventas` y `Clientes` sin agotar la memoria (OutOfMemoryException), la paginación es **100% de lado del servidor (PostgreSQL)**.

- **Where:** Filtra activos o búsquedas previas.
- **OrderBy:** Indexa la información visualmente.
- **Skip & Take:** Trasladado por Entity Framework a sentencias SQL `OFFSET X LIMIT Y`, delegando la sobrecarga al motor de base de datos.
- **CountAsync:** Calcula rápidamente la botonera de la vista web.

**Fragmento real implementado (`VentasController.cs`):**
```csharp
int tamanioPagina = 8;
var consulta = _context.Ventas
    .Where(v => v.Activo)
    .Include(v => v.Cliente)
    .AsQueryable();

int total = await consulta.CountAsync();
var ventas = await consulta
    .OrderByDescending(v => v.FechaVenta)
    .Skip((pagina - 1) * tamanioPagina)
    .Take(tamanioPagina)
    .AsNoTracking()
    .ToListAsync();
```

---

## Consultas LINQ

La Inteligencia de Negocios en `ReportesController` funciona enviando cálculos matemáticos agregados mediante LINQ puro al clúster de base de datos PostgreSQL.
- **Where:** Asegura que los reportes solo sumen dinero de facturas activas (`Where(v => v.Activo)`).
- **OrderByDescending:** Estructura de mayor a menor (`OrderByDescending(x => x.CantidadVendida)`).
- **Skip & Take:** Limita la visualización a Top 5 (`Take(5)`).
- **Sum & Average:** Cálculos financieros directos:
  ```csharp
  // Obtener Ticket Promedio de Compra de Ventas
  public async Task<decimal> GetPromedioVentaAsync() {
      return await _context.Ventas.AnyAsync() 
             ? await _context.Ventas.AverageAsync(v => v.Total) : 0m;
  }
  ```
- **GroupBy:** Agrupamiento complejo multidimensional para consolidar productos más vendidos:
  ```csharp
  var topProductos = await _context.DetalleVentas
      .Where(d => d.Activo)
      .GroupBy(d => d.Producto!.Nombre)
      .Select(g => new TopProductoReporte {
          Producto = g.Key,
          CantidadVendida = g.Sum(x => x.Cantidad),
          TotalRecaudado = g.Sum(x => x.Subtotal)
      })
      .OrderByDescending(x => x.CantidadVendida)
      .Take(5)
      .ToListAsync();
  ```

---

## Dashboard y Reportes

La plataforma posee una vista gerencial unificada:
* **Total facturado:** Indicador primario que acumula la recaudación total de las ventas procesadas.
* **Ticket promedio:** Monto aproximado gastado por un cliente estándar por transacción.
* **Top clientes:** Gráfico de las 5 cuentas que mayor ingreso han inyectado al negocio.
* **Top productos:** Panel con las 5 unidades tecnológicas de mayor salida del inventario.
* **Ventas mensuales:** Extracción cronológica (`FechaVenta.Month`) estructurada por mes calendario para graficar líneas de tendencias anuales.

---

## Generacion masiva de datos

El unico generador oficial para la carga masiva es `Tools/Seed/seed_db.py`. El script usa PostgreSQL `COPY FROM STDIN` mediante `psycopg2`, exige `--dbname`, soporta `--test`, `--seed`, `--counts` y `--no-truncate`, y bloquea por defecto la base `techstoredb` salvo autorizacion explicita con `--allow-production`.

La carga oficial no incluye tablas de ASP.NET Core Identity, migraciones ni registros tecnicos. La distribucion esperada es exactamente:

| Tabla | Cantidad |
|---|---:|
| Garantias | 4 |
| MetodosPago | 4 |
| Categorias | 20 |
| Proveedores | 20 |
| Productos | 500 |
| Clientes | 5,000 |
| Ventas | 300,000 |
| DetalleVentas | 346,976 |
| MovimientosInventario | 347,476 |
| **Total negocio** | **1,000,000** |

La distribucion de detalles es deterministica: 253,024 ventas con un detalle y 46,976 ventas con dos detalles. Los movimientos de inventario se componen de 500 entradas iniciales y 346,976 salidas, una por cada detalle de venta.

### Instalacion de dependencias

```powershell
python -m pip install -r Tools/Seed/requirements-seed.txt
```

### Comandos principales

```powershell
python Tools/Seed/seed_db.py --help
python Tools/Seed/seed_db.py --dbname techstoredb_test --counts official
python Tools/Seed/seed_db.py --dbname techstoredb_test --test
python Tools/Seed/seed_db.py --dbname techstoredb_test --seed 42
python Tools/Seed/seed_db.py --dbname techstoredb_test --counts all
```

Antes de regenerar una base con datos se debe crear un respaldo. Ejemplo por copia local de PostgreSQL:

```powershell
createdb --host localhost --port 5432 --username postgres --template techstoredb_test techstoredb_test_backup_YYYYMMDD_HHMMSS
```

### Consulta SQL de comprobacion

```sql
SELECT
    (SELECT COUNT(*) FROM "Garantias") AS "Garantias",
    (SELECT COUNT(*) FROM "MetodosPago") AS "MetodosPago",
    (SELECT COUNT(*) FROM "Categorias") AS "Categorias",
    (SELECT COUNT(*) FROM "Proveedores") AS "Proveedores",
    (SELECT COUNT(*) FROM "Productos") AS "Productos",
    (SELECT COUNT(*) FROM "Clientes") AS "Clientes",
    (SELECT COUNT(*) FROM "Ventas") AS "Ventas",
    (SELECT COUNT(*) FROM "DetalleVentas") AS "DetalleVentas",
    (SELECT COUNT(*) FROM "MovimientosInventario") AS "MovimientosInventario",
    (
        (SELECT COUNT(*) FROM "Garantias") +
        (SELECT COUNT(*) FROM "MetodosPago") +
        (SELECT COUNT(*) FROM "Categorias") +
        (SELECT COUNT(*) FROM "Proveedores") +
        (SELECT COUNT(*) FROM "Productos") +
        (SELECT COUNT(*) FROM "Clientes") + 
        (SELECT COUNT(*) FROM "Ventas") + 
        (SELECT COUNT(*) FROM "DetalleVentas") +
        (SELECT COUNT(*) FROM "MovimientosInventario")
    ) AS "TotalNegocio";
```

---

## Docker

La plataforma está diseñada para ser completamente virtualizable y portable.

### Dockerfile
Se utiliza compilación Multi-etapa (Multistage build):
1. **Etapa `build-env`**: Emplea `mcr.microsoft.com/dotnet/sdk:10.0` para la compilación y purga (`dotnet publish`).
2. **Etapa `Runtime`**: Mueve solo las DLLs precompiladas a la imagen reducida `mcr.microsoft.com/dotnet/aspnet:10.0` logrando un despliegue muy ligero que expone el puerto para ejecución en Kestrel.

### docker-compose.yml
Declara dos servicios independientes pero orquestados en red interna (`techstore-network`):
1. `db`: Levanta un volumen persistente apuntando a `postgres:15-alpine` para la persistencia del inventario.
2. `web`: Construye automáticamente el contexto del Dockerfile, y sobreescribe las variables de entorno para que el ConnectionString reconozca a `db` como el nuevo anfitrión del motor de base de datos.

---

## Instalación
**Prerrequisitos:** .NET 10 SDK y Servidor PostgreSQL 14+ (Alternativa: Desktop Docker Compose).
1. Clona el código utilizando Git:
   ```bash
   git clone https://github.com/JhonnyRomero/TechStoreMVC.git
   cd TechStoreMVC
   ```

## Configuración
Crea o edita `appsettings.json` o `appsettings.Development.json` con tus credenciales seguras. Asegúrate de modificar `Password` para emparentarlo a tu motor PostgreSQL.
```json
"ConnectionStrings": {
  "DefaultConnection": "Host=localhost;Port=5432;Database=techstoredb;Username=postgres;Password=TU_CONTRASENA"
}
```

## Migraciones
Construye el ecosistema de negocio y tablas en el servidor PostgreSQL, utilizando las clases POCO predefinidas, mediante una simple instrucción C#:

## Ejecución

### dotnet restore
Descarga del registro de Nuget todas las dependencias vitales (Npgsql, EF Core, Microsoft Identity) necesarias para la compilación.
```bash
dotnet restore
```

### dotnet ef database update
El framework inspecciona los archivos C# de la carpeta Migrations y los traduce dinámicamente a transacciones DDL de creación de tablas de forma automática.
```bash
dotnet ef database update
```

### dotnet run
Ejecuta la compilación levantando un web server Kestrel asíncrono, que estará disponible predeterminadamente en `http://localhost:5041`.
```bash
dotnet run
```
*(Opcional) Si deseas probar el ecosistema virtualizado sin instalar PostgreSQL:*
`docker compose up --build -d`

---

## Repositorio GitHub
**Enlace Público Oficial del Proyecto:**
[https://github.com/JhonnyRomero/TechStoreMVC](https://github.com/JhonnyRomero/TechStoreMVC)

---

## Lista completa de evidencias sugeridas para el informe

Para complementar el informe y evidenciar el alcance técnico logrado, el README recomienda documentar las siguientes capturas numeradas:

1. **Evidencia de Arquitectura de Proyecto:** Captura del árbol de carpetas de la solución en Visual Studio mostrando Controllers, Data, Models, Services, Views.
2. **Evidencia del Modelo Relacional (Diagrama ER):** Pantallazo generado de las 9 tablas de negocio interconectadas desde PostgreSQL o DataGrip.
3. **Evidencia de Paginación Fluida de Servidor:** Código implementado en `VentasController` empleando Skip/Take para demostrar optimización de código.
4. **Evidencia de Interceptores de Auditoría:** Método `ApplyAuditingAndSoftDelete()` inyectando fechas universalmente en EF Core.
5. **Formulario de Autoregistro Público (Identity):** Pantalla `/Account/Register` validando reglas estrictas de contraseñas de Identity.
6. **Portal de Inicio de Sesión Corporativo (Login):** Interfaz segura solicitando correo y credenciales administrativas.
7. **Redirección de Access Denied (RBAC):** Página mostrando el bloqueo y prevención de intrusión a interfaces de nivel administrador (`/Account/AccesoDenegado`).
8. **Catálogo de Categorías (CRUD):** Portal que detalla familias de hardware e indica botones relacionales.
9. **Inventario Físico de Productos (CRUD):** Visualización de llaves foráneas transformadas utilizando `.Include()`.
10. **Directorio de Clientes:** Tabla transaccional manejando los 5,000 registros estáticos cargados eficientemente en pantalla.
11. **Catálogo de Proveedores (CRUD):** Evidencia de la validación web DataAnnotations sobre parámetros de emails y teléfonos.
12. **Módulo Central de Ventas (Paginación sobre 300,000 transacciones):** Demostración real de cómo el servidor asimila cientos de miles de registros de caja dentro del millón oficial.
13. **Dashboard Panel Gerencial (LINQ Aggregations):** Ventana de Reportes con métricas gráficas calculadas (Top Clientes, Ticket Promedio).
14. **Ejecución del Seeder Masivo:** Terminal mostrando `Tools/Seed/seed_db.py` insertando 1,000,000 de registros de negocio mediante `COPY FROM STDIN`.
15. **Confirmación SQL del Volumen de Datos:** Sentencia ejecutada sobre pgAdmin o psql demostrando que el total de tablas de negocio incluidas retorna exactamente 1,000,000.
16. **Mapeo de Base de Datos en pgAdmin:** Explorador visual de las tablas de PostgreSQL (tablas de negocio y tablas Identity auto-generadas).
17. **Evidencia de Borrado Lógico (Soft Delete):** Captura demostrando en base de datos PostgreSQL que el registro eliminado sigue allí, pero su columna `Activo` cambió a `False`.
18. **Ejecución Correcta de Contenedores Docker:** Terminal o Docker Desktop informando que ambos contenedores (`web` y `db`) están iniciados y compartiendo datos por volumen.
19. **Ejecución de Migraciones CLI:** Consola demostrando la instrucción `dotnet ef database update` aplicándose exitosamente sin errores de dependencia.
20. **Compilación de la App:** Terminal demostrando que `dotnet run` inició exitosamente exponiendo el servicio Kestrel en su puerto respectivo (ej. puerto 5041).

---

## Conclusiones técnicas

El desarrollo de la plataforma TechStoreMVC permite concluir que la dupla entre **ASP.NET Core MVC (C#) y PostgreSQL** proporciona una infraestructura enormemente escalable y óptima para el diseño de soluciones empresariales transaccionales. Al delegar inteligentemente la lógica relacional restrictiva (paginación LIMIT OFFSET y cálculos agregados de negocio mediante LINQ) a la capa del gestor de base de datos nativo a través del conector Npgsql, se previno totalmente el desbordamiento de memoria tradicional de aplicaciones web monolíticas. Adicionalmente, el patrón centralizado de interceptores implementado en `AppDbContext` aseguró que la lógica de aplicación no se inunde con rutinas repetitivas de actualización temporal, consiguiendo finalmente un motor robusto de transacciones con control de versiones de bases de datos mediante Code-First Migrations y un avanzado estándar de seguridad integrado a través de **ASP.NET Core Identity** e infraestructuras virtualizadas por Docker.
