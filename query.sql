SELECT 
    (SELECT COUNT(*) FROM "Garantias") AS garantias,
    (SELECT COUNT(*) FROM "MetodosPago") AS metodos_pago,
    (SELECT COUNT(*) FROM "Categorias") AS categorias,
    (SELECT COUNT(*) FROM "Proveedores") AS proveedores,
    (SELECT COUNT(*) FROM "Productos") AS productos,
    (SELECT COUNT(*) FROM "Clientes") AS clientes,
    (SELECT COUNT(*) FROM "Ventas") AS ventas,
    (SELECT COUNT(*) FROM "DetalleVentas") AS detalle_ventas,
    (SELECT COUNT(*) FROM "MovimientosInventario") AS movimientos_inventario,
    (SELECT COUNT(*) FROM "Garantias") + 
    (SELECT COUNT(*) FROM "MetodosPago") + 
    (SELECT COUNT(*) FROM "Categorias") + 
    (SELECT COUNT(*) FROM "Proveedores") + 
    (SELECT COUNT(*) FROM "Productos") + 
    (SELECT COUNT(*) FROM "Clientes") + 
    (SELECT COUNT(*) FROM "Ventas") + 
    (SELECT COUNT(*) FROM "DetalleVentas") + 
    (SELECT COUNT(*) FROM "MovimientosInventario") AS total_registros_negocio;
