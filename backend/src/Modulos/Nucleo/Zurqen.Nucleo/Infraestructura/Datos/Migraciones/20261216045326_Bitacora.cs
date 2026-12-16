using System;
using System.Net;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zurqen.Nucleo.Infraestructura.Datos.Migraciones
{
    /// <inheritdoc />
    public partial class Bitacora : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "bitacora",
                schema: "nucleo",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    usuario_id = table.Column<Guid>(type: "uuid", nullable: true),
                    origen = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    accion = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    entidad = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    entidad_id = table.Column<Guid>(type: "uuid", nullable: true),
                    antes = table.Column<string>(type: "jsonb", nullable: true),
                    despues = table.Column<string>(type: "jsonb", nullable: true),
                    ip = table.Column<IPAddress>(type: "inet", nullable: true),
                    creado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    empresa_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_bitacora", x => x.id);
                    table.ForeignKey(
                        name: "fk_bitacora_empresas_empresa_id",
                        column: x => x.empresa_id,
                        principalSchema: "nucleo",
                        principalTable: "empresas",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_bitacora_usuarios_usuario_id",
                        column: x => x.usuario_id,
                        principalSchema: "nucleo",
                        principalTable: "usuarios",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_bitacora_empresa_id_accion",
                schema: "nucleo",
                table: "bitacora",
                columns: new[] { "empresa_id", "accion" });

            migrationBuilder.CreateIndex(
                name: "ix_bitacora_empresa_id_id",
                schema: "nucleo",
                table: "bitacora",
                columns: new[] { "empresa_id", "id" });

            migrationBuilder.CreateIndex(
                name: "ix_bitacora_empresa_id_usuario_id",
                schema: "nucleo",
                table: "bitacora",
                columns: new[] { "empresa_id", "usuario_id" });

            migrationBuilder.CreateIndex(
                name: "ix_bitacora_usuario_id",
                schema: "nucleo",
                table: "bitacora",
                column: "usuario_id");

            // S1, D7 (RF-NUC-05, RNF-CUM-01). Aislada por empresa como cualquier tabla de negocio, e inmutable:
            // zurqen_app solo puede insertar y leer, y los triggers rechazan UPDATE, DELETE y TRUNCATE incluso al dueño.
            // Quitarlos exige un ALTER TABLE a propósito, es decir, una migración revisada en un PR.
            migrationBuilder.Sql("""
                ALTER TABLE nucleo.bitacora ENABLE ROW LEVEL SECURITY;
                ALTER TABLE nucleo.bitacora FORCE ROW LEVEL SECURITY;
                CREATE POLICY aislamiento_empresa ON nucleo.bitacora
                    USING (empresa_id = public.app_empresa_actual())
                    WITH CHECK (empresa_id = public.app_empresa_actual());

                CREATE FUNCTION nucleo.rechazar_cambios_en_bitacora() RETURNS trigger
                    LANGUAGE plpgsql
                    SET search_path = pg_catalog, pg_temp
                    AS $$
                    BEGIN
                        RAISE EXCEPTION 'La bitácora no se puede modificar ni borrar (%).', TG_OP
                            USING ERRCODE = 'insufficient_privilege';
                    END $$;
                CREATE TRIGGER bitacora_sin_cambios BEFORE UPDATE OR DELETE ON nucleo.bitacora
                    FOR EACH ROW EXECUTE FUNCTION nucleo.rechazar_cambios_en_bitacora();
                CREATE TRIGGER bitacora_sin_vaciar BEFORE TRUNCATE ON nucleo.bitacora
                    FOR EACH STATEMENT EXECUTE FUNCTION nucleo.rechazar_cambios_en_bitacora();

                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'zurqen_app') THEN
                        GRANT SELECT, INSERT ON nucleo.bitacora TO zurqen_app;
                    END IF;
                END $$;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Solo en desarrollo: DROP TABLE no dispara los triggers de fila ni el de TRUNCATE.
            migrationBuilder.DropTable(
                name: "bitacora",
                schema: "nucleo");

            migrationBuilder.Sql("DROP FUNCTION IF EXISTS nucleo.rechazar_cambios_en_bitacora();");
        }
    }
}
