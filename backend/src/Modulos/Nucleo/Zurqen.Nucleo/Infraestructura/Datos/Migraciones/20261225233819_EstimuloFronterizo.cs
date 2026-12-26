using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zurqen.Nucleo.Infraestructura.Datos.Migraciones
{
    /// <inheritdoc />
    public partial class EstimuloFronterizo : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "estimulo_fronterizo",
                schema: "nucleo",
                table: "empresas",
                type: "character varying(10)",
                maxLength: 10,
                nullable: false,
                defaultValue: "Ninguno");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "estimulo_fronterizo",
                schema: "nucleo",
                table: "empresas");
        }
    }
}
