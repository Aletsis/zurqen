using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zurqen.Nucleo.Infraestructura.Datos.Migraciones
{
    /// <inheritdoc />
    public partial class SeriesPorSucursal : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "activa",
                schema: "nucleo",
                table: "series",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "predeterminada",
                schema: "nucleo",
                table: "series",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<Guid>(
                name: "sucursal_id",
                schema: "nucleo",
                table: "series",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddUniqueConstraint(
                name: "ak_sucursales_empresa_id_id",
                schema: "nucleo",
                table: "sucursales",
                columns: new[] { "empresa_id", "id" });

            // RF-NUC-09: las series que ya existen pasan a la sucursal activa más antigua de su empresa (la "Matriz", si no se ha
            // desactivado), activas, y la primera de cada tipo queda como predeterminada. FORCE aplica RLS también al dueño
            // (el rol que migra), así que se suspende solo mientras se llenan. Los valores por omisión sobran después.
            migrationBuilder.Sql("""
                ALTER TABLE nucleo.series NO FORCE ROW LEVEL SECURITY;
                ALTER TABLE nucleo.sucursales NO FORCE ROW LEVEL SECURITY;

                UPDATE nucleo.series s
                SET activa = true,
                    predeterminada = NOT EXISTS (
                        SELECT 1 FROM nucleo.series p
                        WHERE p.empresa_id = s.empresa_id AND p.tipo_documento = s.tipo_documento AND p.id < s.id),
                    sucursal_id = (
                        SELECT u.id FROM nucleo.sucursales u
                        WHERE u.empresa_id = s.empresa_id
                        ORDER BY u.activa DESC, u.id
                        LIMIT 1);

                ALTER TABLE nucleo.series FORCE ROW LEVEL SECURITY;
                ALTER TABLE nucleo.sucursales FORCE ROW LEVEL SECURITY;

                ALTER TABLE nucleo.series
                    ALTER COLUMN activa DROP DEFAULT,
                    ALTER COLUMN predeterminada DROP DEFAULT,
                    ALTER COLUMN sucursal_id DROP DEFAULT;
                """);

            migrationBuilder.CreateIndex(
                name: "ix_series_empresa_id_sucursal_id",
                schema: "nucleo",
                table: "series",
                columns: new[] { "empresa_id", "sucursal_id" });

            migrationBuilder.CreateIndex(
                name: "ix_series_sucursal_id_tipo_documento",
                schema: "nucleo",
                table: "series",
                columns: new[] { "sucursal_id", "tipo_documento" },
                unique: true,
                filter: "predeterminada");

            migrationBuilder.AddCheckConstraint(
                name: "ck_series_predeterminada_activa",
                schema: "nucleo",
                table: "series",
                sql: "activa OR NOT predeterminada");

            migrationBuilder.AddCheckConstraint(
                name: "ck_series_siguiente_folio",
                schema: "nucleo",
                table: "series",
                sql: "siguiente_folio >= 1");

            migrationBuilder.AddForeignKey(
                name: "fk_series_sucursales_empresa_id_sucursal_id",
                schema: "nucleo",
                table: "series",
                columns: new[] { "empresa_id", "sucursal_id" },
                principalSchema: "nucleo",
                principalTable: "sucursales",
                principalColumns: new[] { "empresa_id", "id" },
                onDelete: ReferentialAction.Restrict);

            // Una serie se desactiva, no se borra, y no cambia de empresa, de sucursal ni de tipo: sus folios ya son de ellos.
            migrationBuilder.Sql("""
                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'zurqen_app') THEN
                        REVOKE UPDATE, DELETE ON nucleo.series FROM zurqen_app;
                        GRANT UPDATE (prefijo, siguiente_folio, activa, predeterminada) ON nucleo.series TO zurqen_app;
                    END IF;
                END $$;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'zurqen_app') THEN
                        REVOKE UPDATE (prefijo, siguiente_folio, activa, predeterminada) ON nucleo.series FROM zurqen_app;
                        GRANT UPDATE, DELETE ON nucleo.series TO zurqen_app;
                    END IF;
                END $$;
                """);

            migrationBuilder.DropForeignKey(
                name: "fk_series_sucursales_empresa_id_sucursal_id",
                schema: "nucleo",
                table: "series");

            migrationBuilder.DropUniqueConstraint(
                name: "ak_sucursales_empresa_id_id",
                schema: "nucleo",
                table: "sucursales");

            migrationBuilder.DropIndex(
                name: "ix_series_empresa_id_sucursal_id",
                schema: "nucleo",
                table: "series");

            migrationBuilder.DropIndex(
                name: "ix_series_sucursal_id_tipo_documento",
                schema: "nucleo",
                table: "series");

            migrationBuilder.DropCheckConstraint(
                name: "ck_series_predeterminada_activa",
                schema: "nucleo",
                table: "series");

            migrationBuilder.DropCheckConstraint(
                name: "ck_series_siguiente_folio",
                schema: "nucleo",
                table: "series");

            migrationBuilder.DropColumn(
                name: "activa",
                schema: "nucleo",
                table: "series");

            migrationBuilder.DropColumn(
                name: "predeterminada",
                schema: "nucleo",
                table: "series");

            migrationBuilder.DropColumn(
                name: "sucursal_id",
                schema: "nucleo",
                table: "series");
        }
    }
}
