using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zurqen.Nucleo.Infraestructura.Datos.Migraciones
{
    /// <inheritdoc />
    public partial class LogotipoDeEmpresa : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "logotipo_archivo",
                schema: "nucleo",
                table: "empresas",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "logotipo_bytes",
                schema: "nucleo",
                table: "empresas",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "logotipo_tipo_de_contenido",
                schema: "nucleo",
                table: "empresas",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "logotipo_archivo",
                schema: "nucleo",
                table: "empresas");

            migrationBuilder.DropColumn(
                name: "logotipo_bytes",
                schema: "nucleo",
                table: "empresas");

            migrationBuilder.DropColumn(
                name: "logotipo_tipo_de_contenido",
                schema: "nucleo",
                table: "empresas");
        }
    }
}
