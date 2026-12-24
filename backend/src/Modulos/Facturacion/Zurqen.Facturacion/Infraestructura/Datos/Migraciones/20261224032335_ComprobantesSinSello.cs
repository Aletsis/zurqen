using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zurqen.Facturacion.Infraestructura.Datos.Migraciones
{
    /// <inheritdoc />
    public partial class ComprobantesSinSello : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "numero_de_certificado",
                schema: "facturacion",
                table: "comprobantes",
                type: "character(20)",
                fixedLength: true,
                maxLength: 20,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character(20)",
                oldFixedLength: true,
                oldMaxLength: 20);

            migrationBuilder.AddColumn<byte[]>(
                name: "solicitud",
                schema: "facturacion",
                table: "comprobantes",
                type: "bytea",
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_comprobantes_quien_sella",
                schema: "facturacion",
                table: "comprobantes",
                sql: "(numero_de_certificado IS NULL) = (solicitud IS NOT NULL)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_comprobantes_quien_sella",
                schema: "facturacion",
                table: "comprobantes");

            migrationBuilder.DropColumn(
                name: "solicitud",
                schema: "facturacion",
                table: "comprobantes");

            migrationBuilder.AlterColumn<string>(
                name: "numero_de_certificado",
                schema: "facturacion",
                table: "comprobantes",
                type: "character(20)",
                fixedLength: true,
                maxLength: 20,
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "character(20)",
                oldFixedLength: true,
                oldMaxLength: 20,
                oldNullable: true);
        }
    }
}
