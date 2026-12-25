using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zurqen.Facturacion.Infraestructura.Datos.Migraciones
{
    /// <inheritdoc />
    public partial class Descuentos : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_facturas_total",
                schema: "facturacion",
                table: "facturas");

            migrationBuilder.AddColumn<decimal>(
                name: "descuento",
                schema: "facturacion",
                table: "partidas_de_factura",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "tipo_de_descuento",
                schema: "facturacion",
                table: "partidas_de_factura",
                type: "character varying(10)",
                maxLength: 10,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "valor_de_descuento",
                schema: "facturacion",
                table: "partidas_de_factura",
                type: "numeric(18,6)",
                precision: 18,
                scale: 6,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "descuento",
                schema: "facturacion",
                table: "facturas",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "tipo_de_descuento",
                schema: "facturacion",
                table: "facturas",
                type: "character varying(10)",
                maxLength: 10,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "valor_de_descuento",
                schema: "facturacion",
                table: "facturas",
                type: "numeric(18,6)",
                precision: 18,
                scale: 6,
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_partidas_de_factura_descuento",
                schema: "facturacion",
                table: "partidas_de_factura",
                sql: "descuento >= 0 AND descuento < importe AND num_nulls(tipo_de_descuento, valor_de_descuento) IN (0, 2)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_facturas_descuento",
                schema: "facturacion",
                table: "facturas",
                sql: "descuento >= 0 AND (descuento = 0 OR descuento < subtotal) AND num_nulls(tipo_de_descuento, valor_de_descuento) IN (0, 2)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_facturas_total",
                schema: "facturacion",
                table: "facturas",
                sql: "total = subtotal - descuento + total_trasladado - total_retenido");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_partidas_de_factura_descuento",
                schema: "facturacion",
                table: "partidas_de_factura");

            migrationBuilder.DropCheckConstraint(
                name: "ck_facturas_descuento",
                schema: "facturacion",
                table: "facturas");

            migrationBuilder.DropCheckConstraint(
                name: "ck_facturas_total",
                schema: "facturacion",
                table: "facturas");

            migrationBuilder.DropColumn(
                name: "descuento",
                schema: "facturacion",
                table: "partidas_de_factura");

            migrationBuilder.DropColumn(
                name: "tipo_de_descuento",
                schema: "facturacion",
                table: "partidas_de_factura");

            migrationBuilder.DropColumn(
                name: "valor_de_descuento",
                schema: "facturacion",
                table: "partidas_de_factura");

            migrationBuilder.DropColumn(
                name: "descuento",
                schema: "facturacion",
                table: "facturas");

            migrationBuilder.DropColumn(
                name: "tipo_de_descuento",
                schema: "facturacion",
                table: "facturas");

            migrationBuilder.DropColumn(
                name: "valor_de_descuento",
                schema: "facturacion",
                table: "facturas");

            migrationBuilder.AddCheckConstraint(
                name: "ck_facturas_total",
                schema: "facturacion",
                table: "facturas",
                sql: "total = subtotal + total_trasladado - total_retenido");
        }
    }
}
