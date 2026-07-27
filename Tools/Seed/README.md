# Seeder masivo oficial

`seed_db.py` es el unico generador oficial de datos masivos de TechStoreMVC. Usa PostgreSQL `COPY FROM STDIN`, no modifica tablas de ASP.NET Core Identity y bloquea por defecto la base `techstoredb`.

## Instalacion

```powershell
python -m pip install -r Tools/Seed/requirements-seed.txt
```

La conexion usa `--dbname` como parametro obligatorio y toma `PGHOST`, `PGPORT`, `PGUSER` y `PGPASSWORD` del entorno cuando existen.

## Distribucion oficial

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
| Total | 1,000,000 |

La distribucion de detalles es deterministica:

- 253,024 ventas con un detalle.
- 46,976 ventas con dos detalles.
- 0 ventas sin detalles.

Los movimientos de inventario son:

- 500 entradas iniciales, una por producto.
- 346,976 salidas, una por detalle de venta.

## Comandos

Ver ayuda:

```powershell
python Tools/Seed/seed_db.py --help
```

Ver distribucion oficial y SQL de comprobacion sin conectarse:

```powershell
python Tools/Seed/seed_db.py --dbname techstoredb_test --counts official
```

Ejecutar modo prueba sobre una base autorizada:

```powershell
python Tools/Seed/seed_db.py --dbname techstoredb_test --test
```

Ejecutar carga oficial sobre la base de prueba:

```powershell
python Tools/Seed/seed_db.py --dbname techstoredb_test --seed 42
```

Auditar conteos e invariantes actuales:

```powershell
python Tools/Seed/seed_db.py --dbname techstoredb_test --counts all
```

`techstoredb` se rechaza por defecto. Solo se puede habilitar con `--allow-production` y autorizacion explicita.

## Respaldo previo

Antes de regenerar `techstoredb_test`, crear un respaldo fuera de la transaccion del seeder. Ejemplo por copia de base local:

```powershell
createdb --host localhost --port 5432 --username postgres --template techstoredb_test techstoredb_test_backup_YYYYMMDD_HHMMSS
```

Alternativa con dump custom:

```powershell
pg_dump --host localhost --port 5432 --username postgres --format=custom --file backups/techstoredb_test_YYYYMMDD_HHMMSS.dump techstoredb_test
```

## Tablas incluidas y excluidas

Incluidas en el millon oficial: `Garantias`, `MetodosPago`, `Categorias`, `Proveedores`, `Productos`, `Clientes`, `Ventas`, `DetalleVentas`, `MovimientosInventario`.

Excluidas: tablas `AspNet*`, `__EFMigrationsHistory`, configuraciones, metadatos y cualquier tabla tecnica del framework.
