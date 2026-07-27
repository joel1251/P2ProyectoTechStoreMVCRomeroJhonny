#!/usr/bin/env python3
from __future__ import annotations

import argparse
import datetime as dt
import io
import os
import random
import sys
import time
from dataclasses import dataclass
from decimal import Decimal


BUSINESS_TABLES = (
    "Garantias",
    "MetodosPago",
    "Categorias",
    "Proveedores",
    "Productos",
    "Clientes",
    "Ventas",
    "DetalleVentas",
    "MovimientosInventario",
)

PRODUCTION_DB_NAME = "techstoredb"
NULL = r"\N"
UTC = dt.timezone.utc
BASE_DATE = dt.datetime(2026, 1, 1, 9, 0, 0, tzinfo=UTC)


@dataclass(frozen=True)
class SeedConfig:
    name: str
    garantias: int
    metodos_pago: int
    categorias: int
    proveedores: int
    productos: int
    clientes: int
    ventas_un_detalle: int
    ventas_dos_detalles: int
    chunk_size: int

    @property
    def ventas(self) -> int:
        return self.ventas_un_detalle + self.ventas_dos_detalles

    @property
    def detalle_ventas(self) -> int:
        return self.ventas_un_detalle + (self.ventas_dos_detalles * 2)

    @property
    def movimientos_inventario(self) -> int:
        return self.productos + self.detalle_ventas

    @property
    def total(self) -> int:
        return sum(self.expected_counts().values())

    def expected_counts(self) -> dict[str, int]:
        return {
            "Garantias": self.garantias,
            "MetodosPago": self.metodos_pago,
            "Categorias": self.categorias,
            "Proveedores": self.proveedores,
            "Productos": self.productos,
            "Clientes": self.clientes,
            "Ventas": self.ventas,
            "DetalleVentas": self.detalle_ventas,
            "MovimientosInventario": self.movimientos_inventario,
        }


OFFICIAL_CONFIG = SeedConfig(
    name="official",
    garantias=4,
    metodos_pago=4,
    categorias=20,
    proveedores=20,
    productos=500,
    clientes=5_000,
    ventas_un_detalle=253_024,
    ventas_dos_detalles=46_976,
    chunk_size=50_000,
)

TEST_CONFIG = SeedConfig(
    name="test",
    garantias=4,
    metodos_pago=4,
    categorias=5,
    proveedores=5,
    productos=20,
    clientes=100,
    ventas_un_detalle=900,
    ventas_dos_detalles=100,
    chunk_size=1_000,
)

CATEGORY_NAMES = (
    "Laptops",
    "Monitores",
    "Teclados",
    "Ratones",
    "Auriculares",
    "Camaras Web",
    "Discos SSD",
    "Memorias RAM",
    "Tarjetas Graficas",
    "Procesadores",
    "Placas Base",
    "Fuentes de Poder",
    "Gabinetes",
    "Refrigeracion",
    "Impresoras",
    "Escaneres",
    "Tablets",
    "Smartphones",
    "Accesorios USB",
    "Cables y Adaptadores",
)

SUPPLIER_NAMES = (
    "TechSupply S.A.",
    "Digital Imports Ltda.",
    "InnoTech Corp.",
    "MegaElec S.R.L.",
    "Global Components",
    "FastTech Distribuciones",
    "ElectroWorld",
    "ProParts S.A.",
    "NexGen Suppliers",
    "CoreTech S.R.L.",
    "AlphaElec Ltda.",
    "BetaComponents S.A.",
    "GammaTech Corp.",
    "DeltaSupply",
    "EpsilonDistrib",
    "ZetaImports",
    "EtaElectronics",
    "ThetaGlobal",
    "IotaComponents",
    "KappaTech",
)

PRODUCT_ADJECTIVES = (
    "Pro",
    "Ultra",
    "Max",
    "Elite",
    "Plus",
    "Advanced",
    "Premium",
    "Express",
    "Slim",
    "Turbo",
    "Gaming",
    "Business",
    "Wireless",
    "Portable",
    "Smart",
)

FIRST_NAMES = (
    "Carlos",
    "Maria",
    "Jose",
    "Ana",
    "Luis",
    "Laura",
    "Jorge",
    "Carmen",
    "Pedro",
    "Rosa",
    "Miguel",
    "Isabel",
    "Andres",
    "Patricia",
    "Roberto",
    "Claudia",
    "Fernando",
    "Monica",
    "Ricardo",
    "Alejandra",
)

LAST_NAMES = (
    "Garcia",
    "Rodriguez",
    "Martinez",
    "Lopez",
    "Hernandez",
    "Gonzalez",
    "Perez",
    "Sanchez",
    "Ramirez",
    "Torres",
    "Flores",
    "Rivera",
    "Gomez",
    "Diaz",
    "Cruz",
    "Morales",
    "Reyes",
    "Ruiz",
    "Jimenez",
    "Moreno",
)

PRICE_RANGES = (
    (Decimal("400.00"), Decimal("1500.00")),
    (Decimal("120.00"), Decimal("600.00")),
    (Decimal("15.00"), Decimal("120.00")),
    (Decimal("10.00"), Decimal("80.00")),
    (Decimal("20.00"), Decimal("150.00")),
    (Decimal("25.00"), Decimal("120.00")),
    (Decimal("40.00"), Decimal("250.00")),
    (Decimal("30.00"), Decimal("180.00")),
    (Decimal("150.00"), Decimal("900.00")),
    (Decimal("80.00"), Decimal("500.00")),
)


def parse_args() -> argparse.Namespace:
    parser = argparse.ArgumentParser(
        description="Generador oficial de datos masivos para TechStoreMVC."
    )
    parser.add_argument("--dbname", required=True, help="Base PostgreSQL destino.")
    parser.add_argument("--test", action="store_true", help="Usa una distribucion pequena de prueba.")
    parser.add_argument("--seed", type=int, default=42, help="Semilla reproducible. Default: 42.")
    parser.add_argument(
        "--counts",
        nargs="?",
        const="current",
        choices=("current", "official", "all"),
        help="Muestra conteos. Valores: current, official, all.",
    )
    parser.add_argument(
        "--no-truncate",
        action="store_true",
        help="No limpia tablas; solo permitido si las tablas de negocio estan vacias.",
    )
    parser.add_argument(
        "--allow-production",
        action="store_true",
        help="Permite ejecutar contra techstoredb. Requiere confirmacion explicita.",
    )
    parser.add_argument("--host", default=os.getenv("PGHOST", "localhost"))
    parser.add_argument("--port", type=int, default=int(os.getenv("PGPORT", "5432")))
    parser.add_argument("--user", default=os.getenv("PGUSER", "postgres"))
    parser.add_argument(
        "--password-env",
        default="PGPASSWORD",
        help="Nombre de la variable de entorno que contiene la contrasena.",
    )
    parser.add_argument(
        "--chunk-size",
        type=int,
        default=None,
        help="Tamano de lote para ventas/detalles. Default: segun modo.",
    )
    return parser.parse_args()


def config_from_args(args: argparse.Namespace) -> SeedConfig:
    base = TEST_CONFIG if args.test else OFFICIAL_CONFIG
    if args.chunk_size is None:
        return base

    if args.chunk_size <= 0:
        raise ValueError("--chunk-size debe ser mayor que cero.")

    return SeedConfig(
        name=base.name,
        garantias=base.garantias,
        metodos_pago=base.metodos_pago,
        categorias=base.categorias,
        proveedores=base.proveedores,
        productos=base.productos,
        clientes=base.clientes,
        ventas_un_detalle=base.ventas_un_detalle,
        ventas_dos_detalles=base.ventas_dos_detalles,
        chunk_size=args.chunk_size,
    )


def validate_config(config: SeedConfig) -> None:
    expected = config.expected_counts()
    if expected["MovimientosInventario"] != expected["Productos"] + expected["DetalleVentas"]:
        raise ValueError("MovimientosInventario debe ser Productos + DetalleVentas.")
    if config.name == "official" and config.total != 1_000_000:
        raise ValueError(f"La distribucion oficial debe sumar 1,000,000; suma {config.total}.")
    if config.ventas_un_detalle + config.ventas_dos_detalles != config.ventas:
        raise ValueError("La suma de ventas por distribucion no coincide.")


def guard_database_name(args: argparse.Namespace) -> None:
    if args.dbname.lower() == PRODUCTION_DB_NAME and not args.allow_production:
        raise SystemExit(
            "ERROR: techstoredb esta bloqueada por defecto. "
            "Usa --allow-production solo con autorizacion explicita."
        )


def import_psycopg2():
    try:
        import psycopg2
    except ModuleNotFoundError as exc:
        raise SystemExit(
            "ERROR: falta psycopg2. Instala dependencias con "
            "python -m pip install -r Tools/Seed/requirements-seed.txt"
        ) from exc
    return psycopg2


def connect(args: argparse.Namespace, readonly: bool = False):
    psycopg2 = import_psycopg2()
    password = os.getenv(args.password_env)
    kwargs = {
        "host": args.host,
        "port": args.port,
        "dbname": args.dbname,
        "user": args.user,
    }
    if password:
        kwargs["password"] = password

    conn = psycopg2.connect(**kwargs)
    conn.set_session(readonly=readonly, autocommit=False)
    return conn


def timestamp(value: dt.datetime) -> str:
    return value.astimezone(UTC).strftime("%Y-%m-%d %H:%M:%S+00")


def money(value: Decimal) -> str:
    return f"{value.quantize(Decimal('0.01'))}"


def decimal_from_cents(cents: int) -> Decimal:
    return Decimal(cents) / Decimal(100)


def print_distribution(config: SeedConfig) -> None:
    validate_config(config)
    print(f"\n=== DISTRIBUCION {config.name.upper()} ===")
    for table, count in config.expected_counts().items():
        print(f"{table.ljust(24)} {count:>12,}")
    print("-" * 38)
    print(f"{'TOTAL'.ljust(24)} {config.total:>12,}")
    print()
    print("DetalleVentas:")
    print(f"  Ventas con 1 detalle : {config.ventas_un_detalle:,}")
    print(f"  Ventas con 2 detalles: {config.ventas_dos_detalles:,}")
    print(f"  Total detalles       : {config.detalle_ventas:,}")
    print("MovimientosInventario:")
    print(f"  Entradas iniciales   : {config.productos:,}")
    print(f"  Salidas por detalle  : {config.detalle_ventas:,}")
    print(f"  Total movimientos    : {config.movimientos_inventario:,}")
    print()


def print_verification_sql() -> None:
    print("=== SQL DE COMPROBACION DEL MILLON ===")
    print(
        """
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
""".strip()
    )
    print()


def fetch_counts(cursor) -> dict[str, int]:
    counts: dict[str, int] = {}
    for table in BUSINESS_TABLES:
        cursor.execute(f'SELECT COUNT(*) FROM "{table}";')
        counts[table] = int(cursor.fetchone()[0])
    return counts


def fetch_invariants(cursor) -> dict[str, int]:
    queries = {
        "ventas_sin_detalle": """
            SELECT COUNT(*)
            FROM "Ventas" v
            WHERE NOT EXISTS (
                SELECT 1 FROM "DetalleVentas" d WHERE d."VentaId" = v."Id"
            );
        """,
        "ventas_total_incorrecto": """
            SELECT COUNT(*)
            FROM (
                SELECT v."Id", v."Total", COALESCE(SUM(d."Subtotal"), 0) AS total_detalles
                FROM "Ventas" v
                LEFT JOIN "DetalleVentas" d ON d."VentaId" = v."Id"
                GROUP BY v."Id", v."Total"
                HAVING ABS(v."Total" - COALESCE(SUM(d."Subtotal"), 0)) > 0.01
            ) q;
        """,
        "productos_stock_negativo": 'SELECT COUNT(*) FROM "Productos" WHERE "Stock" < 0;',
        "productos_stock_incoherente": """
            SELECT COUNT(*)
            FROM (
                SELECT p."Id", p."Stock",
                       COALESCE(SUM(CASE WHEN m."TipoMovimiento" = 'Entrada' THEN m."Cantidad" ELSE 0 END), 0) -
                       COALESCE(SUM(CASE WHEN m."TipoMovimiento" = 'Salida' THEN m."Cantidad" ELSE 0 END), 0) AS stock_calculado
                FROM "Productos" p
                LEFT JOIN "MovimientosInventario" m ON m."ProductoId" = p."Id"
                GROUP BY p."Id", p."Stock"
                HAVING p."Stock" <> (
                    COALESCE(SUM(CASE WHEN m."TipoMovimiento" = 'Entrada' THEN m."Cantidad" ELSE 0 END), 0) -
                    COALESCE(SUM(CASE WHEN m."TipoMovimiento" = 'Salida' THEN m."Cantidad" ELSE 0 END), 0)
                )
            ) q;
        """,
        "cedulas_duplicadas": """
            SELECT COUNT(*)
            FROM (
                SELECT "Cedula"
                FROM "Clientes"
                GROUP BY "Cedula"
                HAVING COUNT(*) > 1
            ) q;
        """,
        "telefonos_duplicados": """
            SELECT COUNT(*)
            FROM (
                SELECT "Telefono"
                FROM "Clientes"
                WHERE "Telefono" IS NOT NULL
                GROUP BY "Telefono"
                HAVING COUNT(*) > 1
            ) q;
        """,
        "productos_duplicados": """
            SELECT COUNT(*)
            FROM (
                SELECT "Nombre"
                FROM "Productos"
                GROUP BY "Nombre"
                HAVING COUNT(*) > 1
            ) q;
        """,
        "ventas_fk_invalidas": """
            SELECT COUNT(*)
            FROM "Ventas" v
            LEFT JOIN "Clientes" c ON c."Id" = v."ClienteId"
            LEFT JOIN "MetodosPago" mp ON mp."Id" = v."MetodoPagoId"
            WHERE c."Id" IS NULL OR mp."Id" IS NULL;
        """,
        "detalles_fk_invalidas": """
            SELECT COUNT(*)
            FROM "DetalleVentas" d
            LEFT JOIN "Ventas" v ON v."Id" = d."VentaId"
            LEFT JOIN "Productos" p ON p."Id" = d."ProductoId"
            WHERE v."Id" IS NULL OR p."Id" IS NULL;
        """,
        "movimientos_fk_invalidas": """
            SELECT COUNT(*)
            FROM "MovimientosInventario" m
            LEFT JOIN "Productos" p ON p."Id" = m."ProductoId"
            WHERE p."Id" IS NULL;
        """,
    }

    results: dict[str, int] = {}
    for name, sql in queries.items():
        cursor.execute(sql)
        results[name] = int(cursor.fetchone()[0])
    return results


def print_counts_and_invariants(cursor, config: SeedConfig | None = None) -> bool:
    counts = fetch_counts(cursor)
    expected = config.expected_counts() if config else None

    print("\n=== CONTEOS ACTUALES ===")
    all_ok = True
    for table, count in counts.items():
        if expected is None:
            print(f"{table.ljust(24)} {count:>12,}")
            continue

        expected_count = expected[table]
        ok = count == expected_count
        all_ok = all_ok and ok
        status = "OK" if ok else "ERROR"
        print(f"{table.ljust(24)} {count:>12,} esperado {expected_count:>12,} {status}")

    total = sum(counts.values())
    if expected is None:
        print(f"{'TOTAL'.ljust(24)} {total:>12,}")
    else:
        ok = total == config.total
        all_ok = all_ok and ok
        status = "OK" if ok else "ERROR"
        print(f"{'TOTAL'.ljust(24)} {total:>12,} esperado {config.total:>12,} {status}")

    invariants = fetch_invariants(cursor)
    print("\n=== INVARIANTES ===")
    for name, value in invariants.items():
        ok = value == 0
        all_ok = all_ok and ok
        status = "OK" if ok else "ERROR"
        print(f"{name.ljust(32)} {value:>12,} {status}")

    cursor.execute(
        """
        SELECT "TipoMovimiento", COUNT(*), COALESCE(SUM("Cantidad"), 0)
        FROM "MovimientosInventario"
        GROUP BY "TipoMovimiento"
        ORDER BY "TipoMovimiento";
        """
    )
    print("\n=== MOVIMIENTOS POR TIPO ===")
    for tipo, count, quantity in cursor.fetchall():
        print(f"{tipo.ljust(12)} registros {count:>12,} cantidad {int(quantity):>12,}")

    return all_ok


def ensure_empty_business_tables(cursor) -> None:
    counts = fetch_counts(cursor)
    non_empty = {table: count for table, count in counts.items() if count > 0}
    if non_empty:
        details = ", ".join(f"{table}={count:,}" for table, count in non_empty.items())
        raise RuntimeError(
            "--no-truncate solo se permite con tablas de negocio vacias. "
            f"Conteos actuales: {details}"
        )


def truncate_business_tables(cursor) -> None:
    cursor.execute(
        """
        TRUNCATE TABLE
            "MovimientosInventario",
            "DetalleVentas",
            "Ventas",
            "Productos",
            "Categorias",
            "Clientes",
            "Proveedores",
            "Garantias",
            "MetodosPago"
        RESTART IDENTITY CASCADE;
        """
    )


def copy_text(cursor, table: str, columns: tuple[str, ...], data: io.StringIO) -> None:
    quoted_columns = ", ".join(f'"{column}"' for column in columns)
    sql = (
        f'COPY "{table}" ({quoted_columns}) '
        "FROM STDIN WITH (FORMAT text, DELIMITER E'\\t', NULL '\\N')"
    )
    data.seek(0)
    cursor.copy_expert(sql, data)


def seed_catalogs(
    cursor, config: SeedConfig, rng: random.Random
) -> tuple[list[int], list[int], list[int], dict[int, Decimal], dict[int, int]]:
    now = timestamp(BASE_DATE)

    warranties = (
        ("Sin Garantia", 0, "Producto sin cobertura de garantia."),
        ("Garantia Local 12 Meses", 12, "Cobertura estandar por defectos."),
        ("Garantia Extendida 24 Meses", 24, "Cobertura extendida por incidentes tecnicos."),
        ("Garantia de Fabrica 36 Meses", 36, "Cobertura directa del fabricante."),
    )
    methods = ("Efectivo", "Tarjeta de Credito", "Transferencia Bancaria", "PayPal")

    buffer = io.StringIO()
    for idx, (name, months, description) in enumerate(warranties[: config.garantias], start=1):
        buffer.write(f"{idx}\t{name}\t{months}\t{description}\ttrue\t{now}\t{NULL}\t{NULL}\n")
    copy_text(
        cursor,
        "Garantias",
        ("Id", "Nombre", "Meses", "Descripcion", "Activo", "FechaCreacion", "FechaActualizacion", "FechaEliminacion"),
        buffer,
    )

    buffer = io.StringIO()
    for idx, name in enumerate(methods[: config.metodos_pago], start=1):
        buffer.write(f"{idx}\t{name}\ttrue\t{now}\t{NULL}\t{NULL}\n")
    copy_text(
        cursor,
        "MetodosPago",
        ("Id", "Nombre", "Activo", "FechaCreacion", "FechaActualizacion", "FechaEliminacion"),
        buffer,
    )

    buffer = io.StringIO()
    for idx in range(1, config.categorias + 1):
        name = CATEGORY_NAMES[(idx - 1) % len(CATEGORY_NAMES)]
        buffer.write(f"{idx}\t{name}\tCategoria {idx:02d} para pruebas de rendimiento.\ttrue\t{now}\t{NULL}\t{NULL}\n")
    copy_text(
        cursor,
        "Categorias",
        ("Id", "Nombre", "Descripcion", "Activo", "FechaCreacion", "FechaActualizacion", "FechaEliminacion"),
        buffer,
    )

    buffer = io.StringIO()
    for idx in range(1, config.proveedores + 1):
        name = SUPPLIER_NAMES[(idx - 1) % len(SUPPLIER_NAMES)]
        phone = f"+593-9-{idx:03d}-{1000 + idx:04d}"
        email = f"proveedor{idx:02d}@techstore.local"
        buffer.write(f"{idx}\t{name}\t{phone}\t{email}\ttrue\t{now}\t{NULL}\t{NULL}\n")
    copy_text(
        cursor,
        "Proveedores",
        ("Id", "Nombre", "Telefono", "Email", "Activo", "FechaCreacion", "FechaActualizacion", "FechaEliminacion"),
        buffer,
    )

    product_ids: list[int] = []
    product_prices: dict[int, Decimal] = {}
    product_stocks: dict[int, int] = {}

    products = io.StringIO()
    movements = io.StringIO()
    for idx in range(1, config.productos + 1):
        category_id = ((idx - 1) % config.categorias) + 1
        supplier_id = ((idx - 1) % config.proveedores) + 1
        warranty_id = ((idx - 1) % config.garantias) + 1
        category_name = CATEGORY_NAMES[(category_id - 1) % len(CATEGORY_NAMES)]
        adjective = PRODUCT_ADJECTIVES[rng.randrange(len(PRODUCT_ADJECTIVES))]
        price_min, price_max = PRICE_RANGES[(category_id - 1) % len(PRICE_RANGES)]
        cents_min = int(price_min * 100)
        cents_max = int(price_max * 100)
        price = decimal_from_cents(rng.randint(cents_min, cents_max))
        stock = 5_000 + (idx % 500)
        name = f"{category_name} {adjective} TS-{idx:04d}"

        product_ids.append(idx)
        product_prices[idx] = price
        product_stocks[idx] = stock

        products.write(
            f"{idx}\t{name}\t{money(price)}\t{stock}\ttrue\t{now}\t{NULL}\t{NULL}\t"
            f"{category_id}\t{supplier_id}\t{warranty_id}\n"
        )
        movements.write(
            f"{idx}\t{idx}\t{stock}\tEntrada\tInventario inicial oficial\t{NULL}\t"
            f"{now}\t{NULL}\ttrue\t{NULL}\n"
        )

    copy_text(
        cursor,
        "Productos",
        (
            "Id",
            "Nombre",
            "Precio",
            "Stock",
            "Activo",
            "FechaCreacion",
            "FechaActualizacion",
            "FechaEliminacion",
            "CategoriaId",
            "ProveedorId",
            "GarantiaId",
        ),
        products,
    )
    copy_text(
        cursor,
        "MovimientosInventario",
        (
            "Id",
            "ProductoId",
            "Cantidad",
            "TipoMovimiento",
            "Motivo",
            "ReferenciaId",
            "FechaCreacion",
            "FechaActualizacion",
            "Activo",
            "FechaEliminacion",
        ),
        movements,
    )

    return product_ids, list(range(1, config.clientes + 1)), list(range(1, config.metodos_pago + 1)), product_prices, product_stocks


def seed_clients(cursor, config: SeedConfig) -> None:
    buffer = io.StringIO()
    created = timestamp(BASE_DATE + dt.timedelta(minutes=5))
    for idx in range(1, config.clientes + 1):
        first = FIRST_NAMES[(idx - 1) % len(FIRST_NAMES)]
        last = LAST_NAMES[((idx - 1) // len(FIRST_NAMES)) % len(LAST_NAMES)]
        name = f"{first} {last} Cliente {idx:05d}"
        cedula = f"09{idx:08d}"
        phone = f"+593-9-{idx // 10_000:03d}-{idx % 10_000:04d}"
        buffer.write(f"{idx}\t{name}\t{cedula}\t{phone}\ttrue\t{created}\t{NULL}\t{NULL}\t{NULL}\n")

    copy_text(
        cursor,
        "Clientes",
        (
            "Id",
            "Nombre",
            "Cedula",
            "Telefono",
            "Activo",
            "FechaCreacion",
            "FechaActualizacion",
            "FechaEliminacion",
            "ApplicationUserId",
        ),
        buffer,
    )


def details_for_sale(sale_number: int, config: SeedConfig) -> int:
    return 1 if sale_number <= config.ventas_un_detalle else 2


def seed_sales(
    cursor,
    config: SeedConfig,
    rng: random.Random,
    product_prices: dict[int, Decimal],
    product_stocks: dict[int, int],
) -> None:
    sale_id = 1
    detail_id = 1
    movement_id = config.productos + 1

    while sale_id <= config.ventas:
        chunk_end = min(sale_id + config.chunk_size - 1, config.ventas)
        sales = io.StringIO()
        details = io.StringIO()
        movements = io.StringIO()

        for current_sale_id in range(sale_id, chunk_end + 1):
            sale_date = BASE_DATE - dt.timedelta(days=(current_sale_id % 1_095))
            sale_date = sale_date.replace(hour=8 + (current_sale_id % 12), minute=current_sale_id % 60)
            sale_ts = timestamp(sale_date)
            client_id = ((current_sale_id - 1) % config.clientes) + 1
            method_id = ((current_sale_id - 1) % config.metodos_pago) + 1
            total = Decimal("0.00")
            detail_count = details_for_sale(current_sale_id, config)

            for detail_index in range(detail_count):
                product_id = ((detail_id - 1) % config.productos) + 1
                quantity = 1 + ((current_sale_id + detail_index + product_id + rng.randrange(3)) % 3)
                if product_stocks[product_id] < quantity:
                    raise RuntimeError(f"Stock insuficiente para ProductoId={product_id}.")

                price = product_prices[product_id]
                subtotal = price * quantity
                total += subtotal
                product_stocks[product_id] -= quantity

                details.write(
                    f"{detail_id}\t{quantity}\t{money(price)}\t{money(subtotal)}\t"
                    f"{current_sale_id}\t{product_id}\ttrue\t{NULL}\t{sale_ts}\t{NULL}\n"
                )
                movements.write(
                    f"{movement_id}\t{product_id}\t{quantity}\tSalida\tVenta #{current_sale_id}\t"
                    f"{current_sale_id}\t{sale_ts}\t{NULL}\ttrue\t{NULL}\n"
                )
                detail_id += 1
                movement_id += 1

            sales.write(
                f"{current_sale_id}\t{sale_ts}\t{money(total)}\ttrue\t{sale_ts}\t"
                f"{client_id}\t{NULL}\t{NULL}\t{method_id}\n"
            )

        copy_text(
            cursor,
            "Ventas",
            (
                "Id",
                "FechaVenta",
                "Total",
                "Activo",
                "FechaCreacion",
                "ClienteId",
                "FechaActualizacion",
                "FechaEliminacion",
                "MetodoPagoId",
            ),
            sales,
        )
        copy_text(
            cursor,
            "DetalleVentas",
            (
                "Id",
                "Cantidad",
                "PrecioUnitario",
                "Subtotal",
                "VentaId",
                "ProductoId",
                "Activo",
                "FechaActualizacion",
                "FechaCreacion",
                "FechaEliminacion",
            ),
            details,
        )
        copy_text(
            cursor,
            "MovimientosInventario",
            (
                "Id",
                "ProductoId",
                "Cantidad",
                "TipoMovimiento",
                "Motivo",
                "ReferenciaId",
                "FechaCreacion",
                "FechaActualizacion",
                "Activo",
                "FechaEliminacion",
            ),
            movements,
        )

        print(f"Progreso ventas: {chunk_end:,}/{config.ventas:,}", flush=True)
        sale_id = chunk_end + 1


def update_product_stocks(cursor, product_stocks: dict[int, int]) -> None:
    rows = [(stock, product_id) for product_id, stock in product_stocks.items()]
    cursor.executemany('UPDATE "Productos" SET "Stock" = %s WHERE "Id" = %s;', rows)


def sync_sequences(cursor) -> None:
    for table in BUSINESS_TABLES:
        cursor.execute(
            f"""SELECT setval(
                    pg_get_serial_sequence('"{table}"', 'Id'),
                    COALESCE((SELECT MAX("Id") FROM "{table}"), 1),
                    true
                );"""
        )


def run_seed(args: argparse.Namespace, config: SeedConfig) -> None:
    validate_config(config)
    print_distribution(config)

    conn = connect(args, readonly=False)
    cursor = conn.cursor()
    started = time.time()

    try:
        if args.no_truncate:
            print("Validando tablas vacias porque se uso --no-truncate...")
            ensure_empty_business_tables(cursor)
        else:
            print("Limpiando tablas de negocio con TRUNCATE transaccional...")
            truncate_business_tables(cursor)

        rng = random.Random(args.seed)
        product_ids, client_ids, method_ids, product_prices, product_stocks = seed_catalogs(cursor, config, rng)
        if len(product_ids) != config.productos or len(client_ids) != config.clientes or len(method_ids) != config.metodos_pago:
            raise RuntimeError("No se prepararon correctamente las claves base.")

        seed_clients(cursor, config)
        seed_sales(cursor, config, rng, product_prices, product_stocks)
        update_product_stocks(cursor, product_stocks)
        sync_sequences(cursor)

        ok = print_counts_and_invariants(cursor, config)
        if not ok:
            raise RuntimeError("La auditoria final encontro conteos o invariantes invalidos.")

        conn.commit()
        elapsed = time.time() - started
        print(f"\nSeeder completado y confirmado en {elapsed:.2f} segundos.")
    except Exception:
        conn.rollback()
        print("\nERROR: se revirtio la transaccion completa.", file=sys.stderr)
        raise
    finally:
        cursor.close()
        conn.close()


def run_counts(args: argparse.Namespace, config: SeedConfig) -> None:
    mode = args.counts
    if mode in ("official", "all"):
        print_distribution(config)
        print_verification_sql()

    if mode in ("current", "all"):
        conn = connect(args, readonly=True)
        cursor = conn.cursor()
        try:
            print_counts_and_invariants(cursor, config if mode == "all" else None)
            conn.rollback()
        finally:
            cursor.close()
            conn.close()


def main() -> int:
    args = parse_args()
    guard_database_name(args)
    config = config_from_args(args)
    validate_config(config)

    if args.counts:
        run_counts(args, config)
    else:
        run_seed(args, config)

    return 0


if __name__ == "__main__":
    raise SystemExit(main())
