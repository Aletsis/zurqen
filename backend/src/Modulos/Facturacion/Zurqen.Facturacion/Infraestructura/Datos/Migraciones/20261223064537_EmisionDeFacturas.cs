using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zurqen.Facturacion.Infraestructura.Datos.Migraciones
{
    /// <inheritdoc />
    public partial class EmisionDeFacturas : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "clave_de_emision",
                schema: "facturacion",
                table: "facturas",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "fecha_de_expedicion",
                schema: "facturacion",
                table: "facturas",
                type: "timestamp without time zone",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "folio",
                schema: "facturacion",
                table: "facturas",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "lugar_de_expedicion",
                schema: "facturacion",
                table: "facturas",
                type: "character(5)",
                fixedLength: true,
                maxLength: 5,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "prefijo_de_serie",
                schema: "facturacion",
                table: "facturas",
                type: "character varying(25)",
                maxLength: 25,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "comprobantes",
                schema: "facturacion",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    factura_id = table.Column<Guid>(type: "uuid", nullable: false),
                    numero_de_certificado = table.Column<string>(type: "character(20)", fixedLength: true, maxLength: 20, nullable: false),
                    xml = table.Column<byte[]>(type: "bytea", nullable: false),
                    creado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    empresa_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_comprobantes", x => x.id);
                    table.ForeignKey(
                        name: "fk_comprobantes_facturas_factura_id",
                        column: x => x.factura_id,
                        principalSchema: "facturacion",
                        principalTable: "facturas",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_facturas_empresa_id_serie_id_folio",
                schema: "facturacion",
                table: "facturas",
                columns: new[] { "empresa_id", "serie_id", "folio" },
                unique: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_facturas_emision_completa",
                schema: "facturacion",
                table: "facturas",
                sql: "num_nulls(prefijo_de_serie, folio, fecha_de_expedicion, lugar_de_expedicion, clave_de_emision) = CASE WHEN estado = 'Borrador' THEN 5 ELSE 0 END");

            migrationBuilder.CreateIndex(
                name: "ix_comprobantes_empresa_id_factura_id",
                schema: "facturacion",
                table: "comprobantes",
                columns: new[] { "empresa_id", "factura_id" });

            migrationBuilder.CreateIndex(
                name: "ix_comprobantes_factura_id",
                schema: "facturacion",
                table: "comprobantes",
                column: "factura_id",
                unique: true);

            // RNF-SEG-02: aislada por empresa como cualquier tabla de negocio.
            migrationBuilder.Sql("""
                ALTER TABLE facturacion.comprobantes ENABLE ROW LEVEL SECURITY;
                ALTER TABLE facturacion.comprobantes FORCE ROW LEVEL SECURITY;
                CREATE POLICY aislamiento_empresa ON facturacion.comprobantes
                    USING (empresa_id = public.app_empresa_actual())
                    WITH CHECK (empresa_id = public.app_empresa_actual());
                """);

            // Lo sellado es lo que se manda al PAC: la aplicación lo guarda y lo lee, pero no lo cambia ni lo borra.
            migrationBuilder.Sql("""
                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'zurqen_app') THEN
                        GRANT SELECT, INSERT ON facturacion.comprobantes TO zurqen_app;
                    END IF;
                END $$;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "comprobantes",
                schema: "facturacion");

            migrationBuilder.DropIndex(
                name: "ix_facturas_empresa_id_serie_id_folio",
                schema: "facturacion",
                table: "facturas");

            migrationBuilder.DropCheckConstraint(
                name: "ck_facturas_emision_completa",
                schema: "facturacion",
                table: "facturas");

            migrationBuilder.DropColumn(
                name: "clave_de_emision",
                schema: "facturacion",
                table: "facturas");

            migrationBuilder.DropColumn(
                name: "fecha_de_expedicion",
                schema: "facturacion",
                table: "facturas");

            migrationBuilder.DropColumn(
                name: "folio",
                schema: "facturacion",
                table: "facturas");

            migrationBuilder.DropColumn(
                name: "lugar_de_expedicion",
                schema: "facturacion",
                table: "facturas");

            migrationBuilder.DropColumn(
                name: "prefijo_de_serie",
                schema: "facturacion",
                table: "facturas");
        }
    }
}
