using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zurqen.Nucleo.Infraestructura.Datos.Migraciones
{
    /// <inheritdoc />
    public partial class SegundoFactor : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "clave_del_autenticador",
                schema: "nucleo",
                table: "usuarios",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string[]>(
                name: "codigos_de_recuperacion",
                schema: "nucleo",
                table: "usuarios",
                type: "text[]",
                nullable: false,
                defaultValue: new string[0]);

            migrationBuilder.AddColumn<bool>(
                name: "segundo_factor_activo",
                schema: "nucleo",
                table: "usuarios",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<long>(
                name: "ultimo_paso_del_autenticador",
                schema: "nucleo",
                table: "usuarios",
                type: "bigint",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "clave_del_autenticador",
                schema: "nucleo",
                table: "usuarios");

            migrationBuilder.DropColumn(
                name: "codigos_de_recuperacion",
                schema: "nucleo",
                table: "usuarios");

            migrationBuilder.DropColumn(
                name: "segundo_factor_activo",
                schema: "nucleo",
                table: "usuarios");

            migrationBuilder.DropColumn(
                name: "ultimo_paso_del_autenticador",
                schema: "nucleo",
                table: "usuarios");
        }
    }
}
