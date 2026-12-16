using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zurqen.Nucleo.Infraestructura.Datos.Migraciones
{
    /// <inheritdoc />
    public partial class UsuariosDeLaEmpresa : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // S1, PR 7: la contraseña es una para todas las empresas de la persona, así que desde Configuración ›
            // Usuarios solo se restablece si no pertenece a otra. RLS no deja ver sus membresías en otras empresas:
            // esta función responde solo sí o no, y solo por personas con membresía en la empresa activa. Como en
            // buscar_usuario_para_inicio_de_sesion, FORCE aplica RLS también al dueño, que necesita leer la tabla.
            migrationBuilder.Sql("""
                CREATE POLICY consulta_del_dueno ON nucleo.membresias FOR SELECT TO CURRENT_USER USING (true);

                CREATE FUNCTION nucleo.tiene_membresias_en_otras_empresas(persona uuid)
                    RETURNS boolean
                    LANGUAGE sql STABLE SECURITY DEFINER
                    SET search_path = pg_catalog, pg_temp
                    AS $$
                        SELECT EXISTS (
                                SELECT 1 FROM nucleo.membresias m
                                WHERE m.usuario_id = persona AND m.empresa_id = public.app_empresa_actual())
                            AND EXISTS (
                                SELECT 1 FROM nucleo.membresias m
                                WHERE m.usuario_id = persona AND m.empresa_id <> public.app_empresa_actual())
                    $$;
                REVOKE ALL ON FUNCTION nucleo.tiene_membresias_en_otras_empresas(uuid) FROM PUBLIC;

                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'zurqen_app') THEN
                        GRANT EXECUTE ON FUNCTION nucleo.tiene_membresias_en_otras_empresas(uuid) TO zurqen_app;
                    END IF;
                END $$;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP FUNCTION IF EXISTS nucleo.tiene_membresias_en_otras_empresas(uuid);
                DROP POLICY IF EXISTS consulta_del_dueno ON nucleo.membresias;
                """);
        }
    }
}
