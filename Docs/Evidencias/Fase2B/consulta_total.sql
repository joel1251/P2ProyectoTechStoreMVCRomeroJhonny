-- Conteo oficial de registros de negocio para TechStoreMVC.
-- Excluye Identity, __EFMigrationsHistory y tablas tecnicas.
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
