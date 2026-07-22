using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using TechStoreMVC.Models;

namespace TechStoreMVC.Data;

public class AppDbContext : IdentityDbContext<ApplicationUser>
{
    public AppDbContext(DbContextOptions<AppDbContext> options)
        : base(options)
    {
    }

    public DbSet<Categoria> Categorias { get; set; }

    public DbSet<Proveedor> Proveedores { get; set; }

    public DbSet<Producto> Productos { get; set; }

    public DbSet<Cliente> Clientes { get; set; }

    public DbSet<Venta> Ventas { get; set; }

    public DbSet<DetalleVenta> DetalleVentas { get; set; }

    public DbSet<Garantia> Garantias { get; set; }

    public DbSet<MetodoPago> MetodosPago { get; set; }

    public DbSet<MovimientoInventario> MovimientosInventario { get; set; }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        // Filtros globales para borrado lógico (ignoran registros donde Activo == false)
        builder.Entity<Categoria>().HasQueryFilter(e => e.Activo);
        builder.Entity<Proveedor>().HasQueryFilter(e => e.Activo);
        builder.Entity<Producto>().HasQueryFilter(e => e.Activo);
        builder.Entity<Cliente>().HasQueryFilter(e => e.Activo);
        builder.Entity<Venta>().HasQueryFilter(e => e.Activo);
        builder.Entity<DetalleVenta>().HasQueryFilter(e => e.Activo);
        builder.Entity<Garantia>().HasQueryFilter(e => e.Activo);
        builder.Entity<MetodoPago>().HasQueryFilter(e => e.Activo);
        builder.Entity<MovimientoInventario>().HasQueryFilter(e => e.Activo);
    }

    public override int SaveChanges()
    {
        ApplyAuditingAndSoftDelete();
        return base.SaveChanges();
    }

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        ApplyAuditingAndSoftDelete();
        return base.SaveChangesAsync(cancellationToken);
    }

    private void ApplyAuditingAndSoftDelete()
    {
        var entries = ChangeTracker.Entries();

        foreach (var entry in entries)
        {
            // 1. Auditoría automática
            if (entry.Entity is IAuditable auditable)
            {
                if (entry.State == EntityState.Added)
                {
                    auditable.FechaCreacion = DateTime.UtcNow;
                }
                else if (entry.State == EntityState.Modified)
                {
                    auditable.FechaActualizacion = DateTime.UtcNow;
                }
            }

            // 2. Interceptar borrado físico y convertirlo en lógico
            if (entry.Entity is ISoftDeletable softDeletable && entry.State == EntityState.Deleted)
            {
                entry.State = EntityState.Modified;
                softDeletable.Activo = false;
                softDeletable.FechaEliminacion = DateTime.UtcNow;
            }

            // 3. Normalizar DateTime a UTC para PostgreSQL (evita excepciones de zona horaria)
            if (entry.State == EntityState.Added || entry.State == EntityState.Modified)
            {
                foreach (var property in entry.Properties)
                {
                    var type = property.Metadata.ClrType;
                    if ((type == typeof(DateTime) || type == typeof(DateTime?)) && property.CurrentValue is DateTime dt)
                    {
                        if (dt.Kind == DateTimeKind.Unspecified)
                        {
                            property.CurrentValue = DateTime.SpecifyKind(dt, DateTimeKind.Utc);
                        }
                        else if (dt.Kind == DateTimeKind.Local)
                        {
                            property.CurrentValue = dt.ToUniversalTime();
                        }
                    }
                }
            }
        }
    }
}