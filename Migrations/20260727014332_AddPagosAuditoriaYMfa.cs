using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace TechStoreMVC.Migrations
{
    /// <inheritdoc />
    public partial class AddPagosAuditoriaYMfa : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ClaveIdempotencia",
                table: "Ventas",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Estado",
                table: "Ventas",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Pagada");

            migrationBuilder.AddColumn<DateTime>(
                name: "FechaExpiracionReserva",
                table: "Ventas",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "FechaPago",
                table: "Ventas",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "MontoPagado",
                table: "Ventas",
                type: "numeric",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "MotivoEstado",
                table: "Ventas",
                type: "character varying(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ProveedorPago",
                table: "Ventas",
                type: "character varying(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "StockLiberado",
                table: "Ventas",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "AuditLogs",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Fecha = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UsuarioId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: true),
                    Usuario = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    Accion = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    Entidad = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    EntidadId = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    Resultado = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    IpOrigen = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    UserAgent = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    Detalle = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AuditLogs", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "TransaccionesPago",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    VentaId = table.Column<int>(type: "integer", nullable: false),
                    Proveedor = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    Estado = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Monto = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    Moneda = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    ReferenciaExterna = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    ClaveIdempotencia = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    NumeroIntento = table.Column<int>(type: "integer", nullable: false),
                    Resultado = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    MensajeError = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    FechaAprobacion = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    Activo = table.Column<bool>(type: "boolean", nullable: false),
                    FechaCreacion = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    FechaActualizacion = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    FechaEliminacion = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TransaccionesPago", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TransaccionesPago_Ventas_VentaId",
                        column: x => x.VentaId,
                        principalTable: "Ventas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "UsuariosMfa",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    UsuarioId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: false),
                    SecretoProtegido = table.Column<string>(type: "text", nullable: false),
                    Habilitado = table.Column<bool>(type: "boolean", nullable: false),
                    FechaCreacion = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    FechaActivacion = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    FechaDesactivacion = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    UltimoPasoUsado = table.Column<long>(type: "bigint", nullable: false),
                    UltimoDesfasePasos = table.Column<int>(type: "integer", nullable: false),
                    CodigosRecuperacionHash = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    CodigosRecuperacionRestantes = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UsuariosMfa", x => x.Id);
                    table.ForeignKey(
                        name: "FK_UsuariosMfa_AspNetUsers_UsuarioId",
                        column: x => x.UsuarioId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Ventas_ClaveIdempotencia_Unica",
                table: "Ventas",
                column: "ClaveIdempotencia",
                unique: true,
                filter: "\"ClaveIdempotencia\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Ventas_Estado",
                table: "Ventas",
                column: "Estado");

            migrationBuilder.CreateIndex(
                name: "IX_AuditLogs_Accion",
                table: "AuditLogs",
                column: "Accion");

            migrationBuilder.CreateIndex(
                name: "IX_AuditLogs_Fecha",
                table: "AuditLogs",
                column: "Fecha");

            migrationBuilder.CreateIndex(
                name: "IX_AuditLogs_UsuarioId",
                table: "AuditLogs",
                column: "UsuarioId");

            migrationBuilder.CreateIndex(
                name: "IX_TransaccionesPago_ClaveIdempotencia_Unica",
                table: "TransaccionesPago",
                column: "ClaveIdempotencia",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TransaccionesPago_Proveedor_Referencia_Unica",
                table: "TransaccionesPago",
                columns: new[] { "Proveedor", "ReferenciaExterna" },
                unique: true,
                filter: "\"ReferenciaExterna\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_TransaccionesPago_VentaId",
                table: "TransaccionesPago",
                column: "VentaId");

            migrationBuilder.CreateIndex(
                name: "IX_UsuariosMfa_UsuarioId_Unico",
                table: "UsuariosMfa",
                column: "UsuarioId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AuditLogs");

            migrationBuilder.DropTable(
                name: "TransaccionesPago");

            migrationBuilder.DropTable(
                name: "UsuariosMfa");

            migrationBuilder.DropIndex(
                name: "IX_Ventas_ClaveIdempotencia_Unica",
                table: "Ventas");

            migrationBuilder.DropIndex(
                name: "IX_Ventas_Estado",
                table: "Ventas");

            migrationBuilder.DropColumn(
                name: "ClaveIdempotencia",
                table: "Ventas");

            migrationBuilder.DropColumn(
                name: "Estado",
                table: "Ventas");

            migrationBuilder.DropColumn(
                name: "FechaExpiracionReserva",
                table: "Ventas");

            migrationBuilder.DropColumn(
                name: "FechaPago",
                table: "Ventas");

            migrationBuilder.DropColumn(
                name: "MontoPagado",
                table: "Ventas");

            migrationBuilder.DropColumn(
                name: "MotivoEstado",
                table: "Ventas");

            migrationBuilder.DropColumn(
                name: "ProveedorPago",
                table: "Ventas");

            migrationBuilder.DropColumn(
                name: "StockLiberado",
                table: "Ventas");
        }
    }
}
