using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zurqen.Facturacion.Infraestructura.Datos.Migraciones
{
    /// <inheritdoc />
    public partial class CuentasDePac : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "cuentas_de_pac",
                schema: "facturacion",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    proveedor = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    ambiente = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    acceso = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    usuario = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    secreto_version_de_llave = table.Column<int>(type: "integer", nullable: true),
                    secreto_sobre = table.Column<byte[]>(type: "bytea", nullable: true),
                    activa = table.Column<bool>(type: "boolean", nullable: false),
                    motivo_de_pausa = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    pausada_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    creado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    empresa_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_cuentas_de_pac", x => x.id);
                    table.CheckConstraint("ck_cuentas_de_pac_activa_con_secreto", "NOT activa OR secreto_sobre IS NOT NULL");
                    table.CheckConstraint("ck_cuentas_de_pac_pausa", "num_nulls(motivo_de_pausa, pausada_en) IN (0, 2)");
                    table.CheckConstraint("ck_cuentas_de_pac_usuario", "(usuario IS NOT NULL) = (acceso = 'UsuarioYContrasena')");
                });

            migrationBuilder.CreateIndex(
                name: "ix_cuentas_de_pac_empresa_id",
                schema: "facturacion",
                table: "cuentas_de_pac",
                column: "empresa_id",
                unique: true,
                filter: "activa");

            // RNF-SEG-02: aislada por empresa como cualquier tabla de negocio.
            migrationBuilder.Sql("""
                ALTER TABLE facturacion.cuentas_de_pac ENABLE ROW LEVEL SECURITY;
                ALTER TABLE facturacion.cuentas_de_pac FORCE ROW LEVEL SECURITY;
                CREATE POLICY aislamiento_empresa ON facturacion.cuentas_de_pac
                    USING (empresa_id = public.app_empresa_actual())
                    WITH CHECK (empresa_id = public.app_empresa_actual());
                """);

            // Las facturas dicen con qué cuenta se timbraron: no se borran.
            migrationBuilder.Sql("""
                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'zurqen_app') THEN
                        GRANT SELECT, INSERT, UPDATE ON facturacion.cuentas_de_pac TO zurqen_app;
                    END IF;
                END $$;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "cuentas_de_pac",
                schema: "facturacion");
        }
    }
}
