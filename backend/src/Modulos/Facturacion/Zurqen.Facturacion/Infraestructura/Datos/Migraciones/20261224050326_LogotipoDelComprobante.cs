using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zurqen.Facturacion.Infraestructura.Datos.Migraciones
{
    /// <inheritdoc />
    public partial class LogotipoDelComprobante : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "logotipo",
                schema: "facturacion",
                table: "comprobantes",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "logotipo",
                schema: "facturacion",
                table: "comprobantes");
        }
    }
}
