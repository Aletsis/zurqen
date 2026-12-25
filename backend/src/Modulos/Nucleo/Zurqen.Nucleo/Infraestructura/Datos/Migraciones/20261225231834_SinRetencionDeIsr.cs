using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zurqen.Nucleo.Infraestructura.Datos.Migraciones
{
    /// <inheritdoc />
    public partial class SinRetencionDeIsr : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "sin_retencion_de_isr",
                schema: "nucleo",
                table: "empresas",
                type: "boolean",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "sin_retencion_de_isr",
                schema: "nucleo",
                table: "empresas");
        }
    }
}
