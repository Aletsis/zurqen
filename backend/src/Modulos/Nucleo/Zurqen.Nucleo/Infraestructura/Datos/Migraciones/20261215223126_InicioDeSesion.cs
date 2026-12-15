using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zurqen.Nucleo.Infraestructura.Datos.Migraciones
{
    /// <inheritdoc />
    public partial class InicioDeSesion : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "usuarios",
                schema: "nucleo",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    correo = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: false),
                    nombre = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    activo = table.Column<bool>(type: "boolean", nullable: false),
                    hash_de_contrasena = table.Column<string>(type: "text", nullable: true),
                    sello_de_seguridad = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    debe_cambiar_contrasena = table.Column<bool>(type: "boolean", nullable: false),
                    intentos_fallidos = table.Column<int>(type: "integer", nullable: false),
                    bloqueado_hasta = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    creado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_usuarios", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "membresias",
                schema: "nucleo",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    usuario_id = table.Column<Guid>(type: "uuid", nullable: false),
                    funciones = table.Column<string[]>(type: "text[]", nullable: false),
                    activa = table.Column<bool>(type: "boolean", nullable: false),
                    creado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    empresa_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_membresias", x => x.id);
                    table.ForeignKey(
                        name: "fk_membresias_empresas_empresa_id",
                        column: x => x.empresa_id,
                        principalSchema: "nucleo",
                        principalTable: "empresas",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_membresias_usuarios_usuario_id",
                        column: x => x.usuario_id,
                        principalSchema: "nucleo",
                        principalTable: "usuarios",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_membresias_empresa_id_usuario_id",
                schema: "nucleo",
                table: "membresias",
                columns: new[] { "empresa_id", "usuario_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_membresias_usuario_id",
                schema: "nucleo",
                table: "membresias",
                column: "usuario_id");

            migrationBuilder.CreateIndex(
                name: "ix_usuarios_correo",
                schema: "nucleo",
                table: "usuarios",
                column: "correo",
                unique: true);

            // S1, D4. usuarios es global (una persona, una contraseña para todas sus empresas) con RLS propio: cada
            // quien ve su fila y las de quienes tienen membresía en la empresa activa. membresias lleva la política
            // normal de empresa y, solo para leer, las membresías propias (para saber a qué empresa entrar).
            // app_usuario_actual() la fija EmpresaRlsInterceptor junto con app_empresa_actual().
            migrationBuilder.Sql("""
                CREATE FUNCTION public.app_usuario_actual() RETURNS uuid
                    LANGUAGE sql STABLE
                    AS $$ SELECT nullif(current_setting('app.usuario_id', true), '')::uuid $$;

                ALTER TABLE nucleo.membresias ENABLE ROW LEVEL SECURITY;
                ALTER TABLE nucleo.membresias FORCE ROW LEVEL SECURITY;
                CREATE POLICY aislamiento_empresa ON nucleo.membresias
                    USING (empresa_id = public.app_empresa_actual())
                    WITH CHECK (empresa_id = public.app_empresa_actual());
                CREATE POLICY lectura_propia ON nucleo.membresias FOR SELECT
                    USING (usuario_id = public.app_usuario_actual());

                ALTER TABLE nucleo.usuarios ENABLE ROW LEVEL SECURITY;
                ALTER TABLE nucleo.usuarios FORCE ROW LEVEL SECURITY;
                CREATE POLICY propio_o_de_la_empresa ON nucleo.usuarios FOR SELECT
                    USING (id = public.app_usuario_actual() OR EXISTS (
                        SELECT 1 FROM nucleo.membresias m
                        WHERE m.usuario_id = usuarios.id AND m.empresa_id = public.app_empresa_actual()));
                CREATE POLICY modificar_propio_o_de_la_empresa ON nucleo.usuarios FOR UPDATE
                    USING (id = public.app_usuario_actual() OR EXISTS (
                        SELECT 1 FROM nucleo.membresias m
                        WHERE m.usuario_id = usuarios.id AND m.empresa_id = public.app_empresa_actual()))
                    WITH CHECK (id = public.app_usuario_actual() OR EXISTS (
                        SELECT 1 FROM nucleo.membresias m
                        WHERE m.usuario_id = usuarios.id AND m.empresa_id = public.app_empresa_actual()));
                -- Una persona nueva aún no tiene membresía: basta con actuar dentro de una empresa.
                CREATE POLICY alta_desde_una_empresa ON nucleo.usuarios FOR INSERT
                    WITH CHECK (public.app_empresa_actual() IS NOT NULL);
                -- Antes de iniciar sesión no hay usuario ni empresa. FORCE aplica RLS también al dueño, así que la
                -- función de búsqueda (SECURITY DEFINER, corre como el dueño) necesita leer la tabla. CURRENT_USER es
                -- el rol que migra (zurqen_owner), con el que la API nunca se conecta (SeguridadDelHost).
                CREATE POLICY busqueda_del_dueno ON nucleo.usuarios FOR SELECT TO CURRENT_USER USING (true);

                -- Regresa solo el id (o nada) de la persona con ese correo; el resto se lee ya con RLS.
                CREATE FUNCTION nucleo.buscar_usuario_para_inicio_de_sesion(correo text)
                    RETURNS TABLE (id uuid)
                    LANGUAGE sql STABLE SECURITY DEFINER
                    SET search_path = pg_catalog, pg_temp
                    AS $$ SELECT u.id FROM nucleo.usuarios u WHERE u.correo = lower(btrim(buscar_usuario_para_inicio_de_sesion.correo)) LIMIT 1 $$;
                REVOKE ALL ON FUNCTION nucleo.buscar_usuario_para_inicio_de_sesion(text) FROM PUBLIC;

                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'zurqen_app') THEN
                        GRANT SELECT, INSERT, UPDATE ON nucleo.usuarios TO zurqen_app;
                        GRANT SELECT, INSERT, UPDATE, DELETE ON nucleo.membresias TO zurqen_app;
                        GRANT EXECUTE ON FUNCTION public.app_usuario_actual() TO zurqen_app;
                        GRANT EXECUTE ON FUNCTION nucleo.buscar_usuario_para_inicio_de_sesion(text) TO zurqen_app;
                    END IF;
                END $$;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP FUNCTION IF EXISTS nucleo.buscar_usuario_para_inicio_de_sesion(text);");

            migrationBuilder.DropTable(
                name: "membresias",
                schema: "nucleo");

            migrationBuilder.DropTable(
                name: "usuarios",
                schema: "nucleo");

            migrationBuilder.Sql("DROP FUNCTION IF EXISTS public.app_usuario_actual();");
        }
    }
}
