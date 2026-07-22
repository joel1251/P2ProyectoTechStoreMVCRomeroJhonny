using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TechStoreMVC.Migrations
{
    /// <inheritdoc />
    public partial class AddSoftDeleteToMovimientoInventario : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "Activo",
                table: "MovimientosInventario",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "FechaEliminacion",
                table: "MovimientosInventario",
                type: "timestamp with time zone",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Activo",
                table: "MovimientosInventario");

            migrationBuilder.DropColumn(
                name: "FechaEliminacion",
                table: "MovimientosInventario");
        }
    }
}
