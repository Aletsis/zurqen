using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zurqen.Facturacion.Infraestructura.Datos.Migraciones
{
    /// <inheritdoc />
    public partial class FacturaGlobal : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<Guid>(
                name: "producto_id",
                schema: "facturacion",
                table: "partidas_de_factura",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");

            migrationBuilder.AlterColumn<Guid>(
                name: "cliente_id",
                schema: "facturacion",
                table: "facturas",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");

            migrationBuilder.AddColumn<int>(
                name: "anio_de_ventas",
                schema: "facturacion",
                table: "facturas",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "mes_de_ventas",
                schema: "facturacion",
                table: "facturas",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "periodicidad",
                schema: "facturacion",
                table: "facturas",
                type: "character varying(10)",
                maxLength: 10,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ventas_apartadas",
                schema: "facturacion",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    factura_id = table.Column<Guid>(type: "uuid", nullable: false),
                    sucursal_id = table.Column<Guid>(type: "uuid", nullable: false),
                    folio = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    creado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    empresa_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_ventas_apartadas", x => x.id);
                    table.ForeignKey(
                        name: "fk_ventas_apartadas_facturas_factura_id",
                        column: x => x.factura_id,
                        principalSchema: "facturacion",
                        principalTable: "facturas",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.AddCheckConstraint(
                name: "ck_facturas_global",
                schema: "facturacion",
                table: "facturas",
                sql: "num_nulls(periodicidad, mes_de_ventas, anio_de_ventas) = CASE WHEN cliente_id IS NULL THEN 0 ELSE 3 END AND (mes_de_ventas BETWEEN 1 AND 12 OR mes_de_ventas IS NULL)");

            migrationBuilder.CreateIndex(
                name: "ix_ventas_apartadas_empresa_id_sucursal_id_folio",
                schema: "facturacion",
                table: "ventas_apartadas",
                columns: new[] { "empresa_id", "sucursal_id", "folio" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_ventas_apartadas_factura_id",
                schema: "facturacion",
                table: "ventas_apartadas",
                column: "factura_id");

            // RNF-SEG-02: aislada por empresa como cualquier tabla de negocio.
            migrationBuilder.Sql("""
                ALTER TABLE facturacion.ventas_apartadas ENABLE ROW LEVEL SECURITY;
                ALTER TABLE facturacion.ventas_apartadas FORCE ROW LEVEL SECURITY;
                CREATE POLICY aislamiento_empresa ON facturacion.ventas_apartadas
                    USING (empresa_id = public.app_empresa_actual())
                    WITH CHECK (empresa_id = public.app_empresa_actual());
                """);

            migrationBuilder.Sql("""
                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'zurqen_app') THEN
                        GRANT SELECT, INSERT, UPDATE, DELETE ON facturacion.ventas_apartadas TO zurqen_app;
                    END IF;
                END $$;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ventas_apartadas",
                schema: "facturacion");

            migrationBuilder.DropCheckConstraint(
                name: "ck_facturas_global",
                schema: "facturacion",
                table: "facturas");

            migrationBuilder.DropColumn(
                name: "anio_de_ventas",
                schema: "facturacion",
                table: "facturas");

            migrationBuilder.DropColumn(
                name: "mes_de_ventas",
                schema: "facturacion",
                table: "facturas");

            migrationBuilder.DropColumn(
                name: "periodicidad",
                schema: "facturacion",
                table: "facturas");

            migrationBuilder.AlterColumn<Guid>(
                name: "producto_id",
                schema: "facturacion",
                table: "partidas_de_factura",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);

            migrationBuilder.AlterColumn<Guid>(
                name: "cliente_id",
                schema: "facturacion",
                table: "facturas",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);
        }
    }
}
