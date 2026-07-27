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

    public DbSet<TransaccionPago> TransaccionesPago { get; set; }

    /// <summary>Bitácora inmutable. Sin filtro global: el auditor debe verlo todo.</summary>
    public DbSet<AuditLog> AuditLogs { get; set; }

    public DbSet<UsuarioMfa> UsuariosMfa { get; set; }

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
        builder.Entity<TransaccionPago>().HasQueryFilter(e => e.Activo);

        // ── Ventas: estado legible + idempotencia ─────────────────────────
        builder.Entity<Venta>(entidad =>
        {
            // El estado se guarda como texto ("Pendiente", "Pagada"...) para que
            // la evidencia en psql sea autoexplicativa durante la defensa.
            entidad.Property(v => v.Estado)
                   .HasConversion<string>()
                   .HasMaxLength(20);

            // Índice único parcial: dos ventas jamás comparten clave de
            // idempotencia, pero las ventas históricas (clave NULL) no chocan
            // entre sí. Esta es la barrera de base de datos contra la doble compra.
            entidad.HasIndex(v => v.ClaveIdempotencia)
                   .IsUnique()
                   .HasFilter("\"ClaveIdempotencia\" IS NOT NULL")
                   .HasDatabaseName("IX_Ventas_ClaveIdempotencia_Unica");

            entidad.HasIndex(v => v.Estado)
                   .HasDatabaseName("IX_Ventas_Estado");
        });

        // ── Transacciones de pago ─────────────────────────────────────────
        builder.Entity<TransaccionPago>(entidad =>
        {
            entidad.Property(t => t.Estado)
                   .HasConversion<string>()
                   .HasMaxLength(20);

            entidad.HasOne(t => t.Venta)
                   .WithMany(v => v.Transacciones)
                   .HasForeignKey(t => t.VentaId)
                   .OnDelete(DeleteBehavior.Cascade);

            // Un intento por clave: reenviar el formulario reutiliza la fila.
            entidad.HasIndex(t => t.ClaveIdempotencia)
                   .IsUnique()
                   .HasDatabaseName("IX_TransaccionesPago_ClaveIdempotencia_Unica");

            // Una orden del proveedor no puede capturarse dos veces.
            entidad.HasIndex(t => new { t.Proveedor, t.ReferenciaExterna })
                   .IsUnique()
                   .HasFilter("\"ReferenciaExterna\" IS NOT NULL")
                   .HasDatabaseName("IX_TransaccionesPago_Proveedor_Referencia_Unica");
        });

        // ── Bitácora de auditoría ─────────────────────────────────────────
        builder.Entity<AuditLog>(entidad =>
        {
            entidad.HasIndex(a => a.Fecha).HasDatabaseName("IX_AuditLogs_Fecha");
            entidad.HasIndex(a => a.UsuarioId).HasDatabaseName("IX_AuditLogs_UsuarioId");
            entidad.HasIndex(a => a.Accion).HasDatabaseName("IX_AuditLogs_Accion");
        });

        // ── Segundo factor ────────────────────────────────────────────────
        builder.Entity<UsuarioMfa>(entidad =>
        {
            entidad.HasIndex(m => m.UsuarioId)
                   .IsUnique()
                   .HasDatabaseName("IX_UsuariosMfa_UsuarioId_Unico");

            entidad.HasOne(m => m.Usuario)
                   .WithMany()
                   .HasForeignKey(m => m.UsuarioId)
                   .OnDelete(DeleteBehavior.Cascade);
        });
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
