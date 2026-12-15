using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zurqen.Nucleo.Infraestructura.Datos.Migraciones
{
    /// <inheritdoc />
    public partial class Inicial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "nucleo");

            migrationBuilder.CreateTable(
                name: "empresas",
                schema: "nucleo",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    rfc = table.Column<string>(type: "character varying(13)", maxLength: 13, nullable: false),
                    razon_social = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    regimen_fiscal = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    codigo_postal = table.Column<string>(type: "character(5)", fixedLength: true, maxLength: 5, nullable: false),
                    creado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_empresas", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "series",
                schema: "nucleo",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tipo_documento = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    prefijo = table.Column<string>(type: "character varying(25)", maxLength: 25, nullable: false),
                    siguiente_folio = table.Column<long>(type: "bigint", nullable: false),
                    creado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    empresa_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_series", x => x.id);
                    table.ForeignKey(
                        name: "fk_series_empresas_empresa_id",
                        column: x => x.empresa_id,
                        principalSchema: "nucleo",
                        principalTable: "empresas",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_empresas_rfc",
                schema: "nucleo",
                table: "empresas",
                column: "rfc",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_series_empresa_id_tipo_documento_prefijo",
                schema: "nucleo",
                table: "series",
                columns: new[] { "empresa_id", "tipo_documento", "prefijo" },
                unique: true);

            // Aislamiento multiempresa: cada consulta ve solo la empresa fijada en app.empresa_id.
            // FORCE aplica las políticas también al dueño de las tablas; sin empresa activa no hay filas.
            // app_empresa_actual() vive en public porque la usan las políticas de todos los esquemas;
            // el Núcleo la crea porque es el primer módulo que se migra.
            migrationBuilder.Sql("""
                CREATE FUNCTION public.app_empresa_actual() RETURNS uuid
                    LANGUAGE sql STABLE
                    AS $$ SELECT nullif(current_setting('app.empresa_id', true), '')::uuid $$;

                ALTER TABLE nucleo.empresas ENABLE ROW LEVEL SECURITY;
                ALTER TABLE nucleo.empresas FORCE ROW LEVEL SECURITY;
                CREATE POLICY aislamiento_empresa ON nucleo.empresas
                    USING (id = public.app_empresa_actual())
                    WITH CHECK (id = public.app_empresa_actual());

                ALTER TABLE nucleo.series ENABLE ROW LEVEL SECURITY;
                ALTER TABLE nucleo.series FORCE ROW LEVEL SECURITY;
                CREATE POLICY aislamiento_empresa ON nucleo.series
                    USING (empresa_id = public.app_empresa_actual())
                    WITH CHECK (empresa_id = public.app_empresa_actual());

                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'zurqen_app') THEN
                        GRANT USAGE ON SCHEMA nucleo TO zurqen_app;
                        GRANT SELECT, INSERT, UPDATE, DELETE ON nucleo.empresas, nucleo.series TO zurqen_app;
                        GRANT EXECUTE ON FUNCTION public.app_empresa_actual() TO zurqen_app;
                    END IF;
                END $$;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "series",
                schema: "nucleo");

            migrationBuilder.DropTable(
                name: "empresas",
                schema: "nucleo");

            migrationBuilder.Sql("DROP FUNCTION IF EXISTS public.app_empresa_actual();");
        }
    }
}
