using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zurqen.Facturacion.Infraestructura.Datos.Migraciones
{
    /// <inheritdoc />
    public partial class Timbrado : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_comprobantes_empresa_id_factura_id",
                schema: "facturacion",
                table: "comprobantes");

            migrationBuilder.DropIndex(
                name: "ix_comprobantes_factura_id",
                schema: "facturacion",
                table: "comprobantes");

            migrationBuilder.AddColumn<string>(
                name: "codigo_del_pac",
                schema: "facturacion",
                table: "facturas",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "cuenta_de_pac_id",
                schema: "facturacion",
                table: "facturas",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "intento_en_curso_hasta",
                schema: "facturacion",
                table: "facturas",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "intentos",
                schema: "facturacion",
                table: "facturas",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "mensaje_del_pac",
                schema: "facturacion",
                table: "facturas",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "motivo_de_descarte",
                schema: "facturacion",
                table: "facturas",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "proximo_intento_en",
                schema: "facturacion",
                table: "facturas",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "sellados",
                schema: "facturacion",
                table: "facturas",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "vence_en",
                schema: "facturacion",
                table: "facturas",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "numero",
                schema: "facturacion",
                table: "comprobantes",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "timbres",
                schema: "facturacion",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    factura_id = table.Column<Guid>(type: "uuid", nullable: false),
                    comprobante_id = table.Column<Guid>(type: "uuid", nullable: false),
                    uuid = table.Column<Guid>(type: "uuid", nullable: false),
                    fecha = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    rfc_del_pac = table.Column<string>(type: "character varying(13)", maxLength: 13, nullable: false),
                    sello_del_sat = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    numero_de_certificado_del_sat = table.Column<string>(type: "character(20)", fixedLength: true, maxLength: 20, nullable: false),
                    xml = table.Column<byte[]>(type: "bytea", nullable: false),
                    creado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    empresa_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_timbres", x => x.id);
                    table.ForeignKey(
                        name: "fk_timbres_comprobantes_comprobante_id",
                        column: x => x.comprobante_id,
                        principalSchema: "facturacion",
                        principalTable: "comprobantes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_timbres_facturas_factura_id",
                        column: x => x.factura_id,
                        principalSchema: "facturacion",
                        principalTable: "facturas",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_facturas_cuenta_de_pac_id",
                schema: "facturacion",
                table: "facturas",
                column: "cuenta_de_pac_id");

            migrationBuilder.CreateIndex(
                name: "ix_facturas_empresa_id_estado",
                schema: "facturacion",
                table: "facturas",
                columns: new[] { "empresa_id", "estado" },
                filter: "estado IN ('Rechazada', 'Vencida')");

            migrationBuilder.CreateIndex(
                name: "ix_facturas_empresa_id_proximo_intento_en",
                schema: "facturacion",
                table: "facturas",
                columns: new[] { "empresa_id", "proximo_intento_en" },
                filter: "proximo_intento_en IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "ck_facturas_descarte",
                schema: "facturacion",
                table: "facturas",
                sql: "(motivo_de_descarte IS NOT NULL) = (estado = 'Descartada')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_facturas_en_turno",
                schema: "facturacion",
                table: "facturas",
                sql: "CASE WHEN proximo_intento_en IS NULL THEN intento_en_curso_hasta IS NULL ELSE estado IN ('PorTimbrar', 'Vencida') AND cuenta_de_pac_id IS NOT NULL AND vence_en IS NOT NULL END");

            migrationBuilder.CreateIndex(
                name: "ix_comprobantes_factura_id_numero",
                schema: "facturacion",
                table: "comprobantes",
                columns: new[] { "factura_id", "numero" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_timbres_comprobante_id",
                schema: "facturacion",
                table: "timbres",
                column: "comprobante_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_timbres_empresa_id_uuid",
                schema: "facturacion",
                table: "timbres",
                columns: new[] { "empresa_id", "uuid" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_timbres_factura_id",
                schema: "facturacion",
                table: "timbres",
                column: "factura_id",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "fk_facturas_cuentas_de_pac_cuenta_de_pac_id",
                schema: "facturacion",
                table: "facturas",
                column: "cuenta_de_pac_id",
                principalSchema: "facturacion",
                principalTable: "cuentas_de_pac",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            // RNF-SEG-02: aislada por empresa como cualquier tabla de negocio.
            migrationBuilder.Sql("""
                ALTER TABLE facturacion.timbres ENABLE ROW LEVEL SECURITY;
                ALTER TABLE facturacion.timbres FORCE ROW LEVEL SECURITY;
                CREATE POLICY aislamiento_empresa ON facturacion.timbres
                    USING (empresa_id = public.app_empresa_actual())
                    WITH CHECK (empresa_id = public.app_empresa_actual());
                """);

            // RF-FAC-05 y RNF-CUM-01: una factura timbrada, sus partidas y su timbre no se cambian ni se borran, aunque lo intente
            // el dueño de la tabla.
            migrationBuilder.Sql("""
                CREATE FUNCTION facturacion.rechazar_cambios_en_lo_timbrado() RETURNS trigger
                    LANGUAGE plpgsql
                    SET search_path = pg_catalog, pg_temp
                    AS $$
                    BEGIN
                        RAISE EXCEPTION 'Una factura timbrada no se cambia ni se borra (% en %).', TG_OP, TG_TABLE_NAME
                            USING ERRCODE = 'insufficient_privilege';
                    END $$;
                CREATE TRIGGER timbres_sin_cambios BEFORE UPDATE OR DELETE ON facturacion.timbres
                    FOR EACH ROW EXECUTE FUNCTION facturacion.rechazar_cambios_en_lo_timbrado();
                CREATE TRIGGER timbres_sin_vaciar BEFORE TRUNCATE ON facturacion.timbres
                    FOR EACH STATEMENT EXECUTE FUNCTION facturacion.rechazar_cambios_en_lo_timbrado();
                CREATE TRIGGER facturas_timbradas_sin_cambios BEFORE UPDATE OR DELETE ON facturacion.facturas
                    FOR EACH ROW WHEN (OLD.estado = 'Timbrada')
                    EXECUTE FUNCTION facturacion.rechazar_cambios_en_lo_timbrado();

                CREATE FUNCTION facturacion.revisar_partida_sin_timbrar() RETURNS trigger
                    LANGUAGE plpgsql
                    SET search_path = pg_catalog, pg_temp
                    AS $$
                    DECLARE
                        fila jsonb := to_jsonb(CASE WHEN TG_OP = 'INSERT' THEN NEW ELSE OLD END);
                    BEGIN
                        IF EXISTS (
                            SELECT 1 FROM facturacion.facturas f
                            WHERE f.estado = 'Timbrada' AND f.id = CASE TG_TABLE_NAME
                                WHEN 'partidas_de_factura' THEN (fila->>'factura_id')::uuid
                                ELSE (SELECT p.factura_id FROM facturacion.partidas_de_factura p
                                      WHERE p.id = (fila->>'partida_id')::uuid)
                            END)
                        THEN
                            RAISE EXCEPTION 'Una factura timbrada no se cambia ni se borra (% en %).', TG_OP, TG_TABLE_NAME
                                USING ERRCODE = 'insufficient_privilege';
                        END IF;
                        RETURN CASE WHEN TG_OP = 'DELETE' THEN OLD ELSE NEW END;
                    END $$;
                CREATE TRIGGER partidas_timbradas_sin_cambios
                    BEFORE INSERT OR UPDATE OR DELETE ON facturacion.partidas_de_factura
                    FOR EACH ROW EXECUTE FUNCTION facturacion.revisar_partida_sin_timbrar();
                CREATE TRIGGER impuestos_timbrados_sin_cambios
                    BEFORE INSERT OR UPDATE OR DELETE ON facturacion.impuestos_de_partida
                    FOR EACH ROW EXECUTE FUNCTION facturacion.revisar_partida_sin_timbrar();
                """);

            migrationBuilder.Sql("""
                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'zurqen_app') THEN
                        GRANT SELECT, INSERT ON facturacion.timbres TO zurqen_app;
                    END IF;
                END $$;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP TRIGGER impuestos_timbrados_sin_cambios ON facturacion.impuestos_de_partida;
                DROP TRIGGER partidas_timbradas_sin_cambios ON facturacion.partidas_de_factura;
                DROP TRIGGER facturas_timbradas_sin_cambios ON facturacion.facturas;
                DROP FUNCTION facturacion.revisar_partida_sin_timbrar();
                DROP FUNCTION facturacion.rechazar_cambios_en_lo_timbrado() CASCADE;
                """);

            migrationBuilder.DropForeignKey(
                name: "fk_facturas_cuentas_de_pac_cuenta_de_pac_id",
                schema: "facturacion",
                table: "facturas");

            migrationBuilder.DropTable(
                name: "timbres",
                schema: "facturacion");

            migrationBuilder.DropIndex(
                name: "ix_facturas_cuenta_de_pac_id",
                schema: "facturacion",
                table: "facturas");

            migrationBuilder.DropIndex(
                name: "ix_facturas_empresa_id_estado",
                schema: "facturacion",
                table: "facturas");

            migrationBuilder.DropIndex(
                name: "ix_facturas_empresa_id_proximo_intento_en",
                schema: "facturacion",
                table: "facturas");

            migrationBuilder.DropCheckConstraint(
                name: "ck_facturas_descarte",
                schema: "facturacion",
                table: "facturas");

            migrationBuilder.DropCheckConstraint(
                name: "ck_facturas_en_turno",
                schema: "facturacion",
                table: "facturas");

            migrationBuilder.DropIndex(
                name: "ix_comprobantes_factura_id_numero",
                schema: "facturacion",
                table: "comprobantes");

            migrationBuilder.DropColumn(
                name: "codigo_del_pac",
                schema: "facturacion",
                table: "facturas");

            migrationBuilder.DropColumn(
                name: "cuenta_de_pac_id",
                schema: "facturacion",
                table: "facturas");

            migrationBuilder.DropColumn(
                name: "intento_en_curso_hasta",
                schema: "facturacion",
                table: "facturas");

            migrationBuilder.DropColumn(
                name: "intentos",
                schema: "facturacion",
                table: "facturas");

            migrationBuilder.DropColumn(
                name: "mensaje_del_pac",
                schema: "facturacion",
                table: "facturas");

            migrationBuilder.DropColumn(
                name: "motivo_de_descarte",
                schema: "facturacion",
                table: "facturas");

            migrationBuilder.DropColumn(
                name: "proximo_intento_en",
                schema: "facturacion",
                table: "facturas");

            migrationBuilder.DropColumn(
                name: "sellados",
                schema: "facturacion",
                table: "facturas");

            migrationBuilder.DropColumn(
                name: "vence_en",
                schema: "facturacion",
                table: "facturas");

            migrationBuilder.DropColumn(
                name: "numero",
                schema: "facturacion",
                table: "comprobantes");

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
        }
    }
}
