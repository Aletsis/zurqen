using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zurqen.Comercial.Infraestructura.Datos.Migraciones
{
    /// <inheritdoc />
    public partial class RetencionDeIvaEnProductos : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "retencion_de_iva",
                schema: "comercial",
                table: "productos",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Ninguna");

            migrationBuilder.AddCheckConstraint(
                name: "ck_productos_retencion_con_iva",
                schema: "comercial",
                table: "productos",
                sql: "retencion_de_iva = 'Ninguna' OR coalesce(iva IN ('Tasa16', 'Tasa8'), false)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_productos_retencion_con_iva",
                schema: "comercial",
                table: "productos");

            migrationBuilder.DropColumn(
                name: "retencion_de_iva",
                schema: "comercial",
                table: "productos");
        }
    }
}
