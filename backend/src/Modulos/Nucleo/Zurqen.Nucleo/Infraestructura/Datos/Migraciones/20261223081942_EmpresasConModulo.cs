using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zurqen.Nucleo.Infraestructura.Datos.Migraciones
{
    /// <inheritdoc />
    public partial class EmpresasConModulo : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // S3, D4: el Worker recorre las empresas con un módulo activo, y sin empresa activa RLS no le deja ver ninguna.
            // La función regresa solo sus ids; con cada uno pone la empresa activa y trabaja bajo RLS. FORCE aplica RLS
            // también al dueño, que necesita leer la tabla.
            migrationBuilder.Sql("""
                CREATE POLICY consulta_del_dueno ON nucleo.modulos_de_empresa FOR SELECT TO CURRENT_USER USING (true);

                CREATE FUNCTION nucleo.empresas_con_modulo(modulo text)
                    RETURNS SETOF uuid
                    LANGUAGE sql STABLE SECURITY DEFINER
                    SET search_path = pg_catalog, pg_temp
                    AS $$
                        SELECT m.empresa_id FROM nucleo.modulos_de_empresa m
                        WHERE m.clave = modulo AND m.activo
                        ORDER BY m.empresa_id
                    $$;
                REVOKE ALL ON FUNCTION nucleo.empresas_con_modulo(text) FROM PUBLIC;

                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'zurqen_app') THEN
                        GRANT EXECUTE ON FUNCTION nucleo.empresas_con_modulo(text) TO zurqen_app;
                    END IF;
                END $$;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP FUNCTION nucleo.empresas_con_modulo(text);
                DROP POLICY consulta_del_dueno ON nucleo.modulos_de_empresa;
                """);
        }
    }
}
