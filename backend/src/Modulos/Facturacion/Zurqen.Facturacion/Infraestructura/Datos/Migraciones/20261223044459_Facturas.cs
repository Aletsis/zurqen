using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zurqen.Facturacion.Infraestructura.Datos.Migraciones
{
    /// <inheritdoc />
    public partial class Facturas : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "facturacion");

            migrationBuilder.CreateTable(
                name: "facturas",
                schema: "facturacion",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    estado = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    sucursal_id = table.Column<Guid>(type: "uuid", nullable: false),
                    serie_id = table.Column<Guid>(type: "uuid", nullable: false),
                    cliente_id = table.Column<Guid>(type: "uuid", nullable: false),
                    nombre_del_cliente = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    rfc = table.Column<string>(type: "character varying(13)", maxLength: 13, nullable: true),
                    nombre_fiscal = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    regimen_fiscal = table.Column<string>(type: "character(3)", fixedLength: true, maxLength: 3, nullable: true),
                    codigo_postal = table.Column<string>(type: "character(5)", fixedLength: true, maxLength: 5, nullable: true),
                    uso_cfdi = table.Column<string>(type: "character varying(4)", maxLength: 4, nullable: false),
                    metodo_pago = table.Column<string>(type: "character(3)", fixedLength: true, maxLength: 3, nullable: false),
                    forma_pago = table.Column<string>(type: "character(2)", fixedLength: true, maxLength: 2, nullable: false),
                    observaciones = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    origen_modulo = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    origen_documento_id = table.Column<Guid>(type: "uuid", nullable: true),
                    subtotal = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    total_trasladado = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    total_retenido = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    total = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    busqueda = table.Column<string>(type: "text", nullable: false),
                    creado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    empresa_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_facturas", x => x.id);
                    table.CheckConstraint("ck_facturas_origen_completo", "num_nulls(origen_modulo, origen_documento_id) IN (0, 2)");
                    table.CheckConstraint("ck_facturas_receptor_completo", "num_nulls(rfc, nombre_fiscal, regimen_fiscal, codigo_postal) IN (0, 4)");
                    table.CheckConstraint("ck_facturas_total", "total = subtotal + total_trasladado - total_retenido");
                });

            migrationBuilder.CreateTable(
                name: "partidas_de_factura",
                schema: "facturacion",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    factura_id = table.Column<Guid>(type: "uuid", nullable: false),
                    orden = table.Column<int>(type: "integer", nullable: false),
                    producto_id = table.Column<Guid>(type: "uuid", nullable: false),
                    descripcion = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    numero_identificacion = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    clave_prod_serv = table.Column<string>(type: "character(8)", fixedLength: true, maxLength: 8, nullable: false),
                    clave_unidad = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    objeto_imp = table.Column<string>(type: "character(2)", fixedLength: true, maxLength: 2, nullable: false),
                    cantidad = table.Column<decimal>(type: "numeric(18,6)", precision: 18, scale: 6, nullable: false),
                    valor_unitario = table.Column<decimal>(type: "numeric(18,6)", precision: 18, scale: 6, nullable: false),
                    importe = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    creado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    empresa_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_partidas_de_factura", x => x.id);
                    table.CheckConstraint("ck_partidas_de_factura_positivas", "cantidad > 0 AND valor_unitario > 0 AND importe > 0");
                    table.ForeignKey(
                        name: "fk_partidas_de_factura_facturas_factura_id",
                        column: x => x.factura_id,
                        principalSchema: "facturacion",
                        principalTable: "facturas",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "impuestos_de_partida",
                schema: "facturacion",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    partida_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tipo = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    orden = table.Column<int>(type: "integer", nullable: false),
                    impuesto = table.Column<string>(type: "character(3)", fixedLength: true, maxLength: 3, nullable: false),
                    factor = table.Column<string>(type: "character varying(6)", maxLength: 6, nullable: false),
                    tasa = table.Column<decimal>(type: "numeric(8,6)", precision: 8, scale: 6, nullable: true),
                    @base = table.Column<decimal>(name: "base", type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    importe = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                    creado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    empresa_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_impuestos_de_partida", x => x.id);
                    table.CheckConstraint("ck_impuestos_de_partida_exento", "num_nulls(tasa, importe) = CASE WHEN factor = 'Exento' THEN 2 ELSE 0 END");
                    table.ForeignKey(
                        name: "fk_impuestos_de_partida_partidas_de_factura_partida_id",
                        column: x => x.partida_id,
                        principalSchema: "facturacion",
                        principalTable: "partidas_de_factura",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_facturas_empresa_id_id",
                schema: "facturacion",
                table: "facturas",
                columns: new[] { "empresa_id", "id" });

            migrationBuilder.CreateIndex(
                name: "ix_impuestos_de_partida_empresa_id_partida_id",
                schema: "facturacion",
                table: "impuestos_de_partida",
                columns: new[] { "empresa_id", "partida_id" });

            migrationBuilder.CreateIndex(
                name: "ix_impuestos_de_partida_partida_id",
                schema: "facturacion",
                table: "impuestos_de_partida",
                column: "partida_id");

            migrationBuilder.CreateIndex(
                name: "ix_partidas_de_factura_empresa_id_factura_id",
                schema: "facturacion",
                table: "partidas_de_factura",
                columns: new[] { "empresa_id", "factura_id" });

            migrationBuilder.CreateIndex(
                name: "ix_partidas_de_factura_factura_id",
                schema: "facturacion",
                table: "partidas_de_factura",
                column: "factura_id");

            // RNF-SEG-02: aisladas por empresa como cualquier tabla de negocio. El DELETE es para los borradores, que al
            // guardarse reemplazan sus partidas; lo timbrado lo protegerá un trigger (RF-FAC-05).
            foreach (var tabla in new[] { "facturas", "partidas_de_factura", "impuestos_de_partida" })
            {
                migrationBuilder.Sql($"""
                    ALTER TABLE facturacion.{tabla} ENABLE ROW LEVEL SECURITY;
                    ALTER TABLE facturacion.{tabla} FORCE ROW LEVEL SECURITY;
                    CREATE POLICY aislamiento_empresa ON facturacion.{tabla}
                        USING (empresa_id = public.app_empresa_actual())
                        WITH CHECK (empresa_id = public.app_empresa_actual());
                    """);
            }

            migrationBuilder.Sql("""
                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'zurqen_app') THEN
                        GRANT USAGE ON SCHEMA facturacion TO zurqen_app;
                        GRANT SELECT, INSERT, UPDATE, DELETE
                            ON facturacion.facturas, facturacion.partidas_de_factura, facturacion.impuestos_de_partida
                            TO zurqen_app;
                    END IF;
                END $$;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "impuestos_de_partida",
                schema: "facturacion");

            migrationBuilder.DropTable(
                name: "partidas_de_factura",
                schema: "facturacion");

            migrationBuilder.DropTable(
                name: "facturas",
                schema: "facturacion");
        }
    }
}
