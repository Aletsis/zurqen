using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zurqen.Fiscal.Infraestructura.Datos.Migraciones
{
    /// <summary>
    /// S2 · PR 2 (RF-FIS-01): catálogos del SAT. Son globales, iguales para todas las empresas (S2, D3), así que no llevan
    /// empresa_id ni RLS (excepción documentada en CLAUDE.md). zurqen_app solo los lee; los escribe el comando
    /// importar-catalogos con el rol zurqen_catalogos, que no puede borrar. pg_trgm da la búsqueda por cualquier parte
    /// del texto en c_ClaveProdServ (≈52 mil filas) y c_CodigoPostal (≈95 mil).
    /// </summary>
    public partial class CatalogosSat : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "fiscal");

            migrationBuilder.AlterDatabase()
                .Annotation("Npgsql:PostgresExtension:pg_trgm", ",,");

            migrationBuilder.CreateTable(
                name: "claves_de_catalogo",
                schema: "fiscal",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    catalogo = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    identidad = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    clave = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    descripcion = table.Column<string>(type: "text", nullable: false),
                    busqueda = table.Column<string>(type: "text", nullable: false),
                    vigente_desde = table.Column<DateOnly>(type: "date", nullable: false),
                    vigente_hasta = table.Column<DateOnly>(type: "date", nullable: true),
                    atributos = table.Column<string>(type: "jsonb", nullable: false),
                    actualizada_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    creado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_claves_de_catalogo", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "importaciones_de_catalogo",
                schema: "fiscal",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    catalogo = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    version = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    revision = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    publicado_el = table.Column<DateOnly>(type: "date", nullable: true),
                    archivo = table.Column<string>(type: "character varying(260)", maxLength: 260, nullable: false),
                    filas = table.Column<int>(type: "integer", nullable: false),
                    nuevas = table.Column<int>(type: "integer", nullable: false),
                    cambiadas = table.Column<int>(type: "integer", nullable: false),
                    creado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_importaciones_de_catalogo", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_claves_de_catalogo_busqueda",
                schema: "fiscal",
                table: "claves_de_catalogo",
                column: "busqueda")
                .Annotation("Npgsql:IndexMethod", "gin")
                .Annotation("Npgsql:IndexOperators", new[] { "gin_trgm_ops" });

            migrationBuilder.CreateIndex(
                name: "ix_claves_de_catalogo_catalogo_clave",
                schema: "fiscal",
                table: "claves_de_catalogo",
                columns: new[] { "catalogo", "clave" });

            migrationBuilder.CreateIndex(
                name: "ix_claves_de_catalogo_catalogo_identidad",
                schema: "fiscal",
                table: "claves_de_catalogo",
                columns: new[] { "catalogo", "identidad" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_importaciones_de_catalogo_catalogo_creado_en",
                schema: "fiscal",
                table: "importaciones_de_catalogo",
                columns: new[] { "catalogo", "creado_en" });

            migrationBuilder.Sql("""
                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'zurqen_app') THEN
                        GRANT USAGE ON SCHEMA fiscal TO zurqen_app;
                        GRANT SELECT ON fiscal.claves_de_catalogo, fiscal.importaciones_de_catalogo TO zurqen_app;
                    END IF;
                    IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'zurqen_catalogos') THEN
                        GRANT USAGE ON SCHEMA fiscal TO zurqen_catalogos;
                        GRANT SELECT, INSERT, UPDATE ON fiscal.claves_de_catalogo TO zurqen_catalogos;
                        GRANT SELECT, INSERT ON fiscal.importaciones_de_catalogo TO zurqen_catalogos;
                    END IF;
                END $$;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "claves_de_catalogo",
                schema: "fiscal");

            migrationBuilder.DropTable(
                name: "importaciones_de_catalogo",
                schema: "fiscal");
        }
    }
}
