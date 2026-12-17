using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zurqen.Nucleo.Infraestructura.Datos.Migraciones
{
    /// <summary>
    /// S1 · PR 11 (RNF-SEG-06): tabla global de una sola fila con el modo con que se instaló ZURQEN. No es de ninguna
    /// empresa, así que no lleva empresa_id ni RLS (excepción documentada en CLAUDE.md). La fila la escribe el primer
    /// host que arranca; zurqen_app puede leerla, crearla y cambiarla (el comando del Worker), pero nadie puede
    /// borrarla ni vaciar la tabla.
    /// </summary>
    public partial class ModoDeInstalacion : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "instalacion",
                schema: "nucleo",
                columns: table => new
                {
                    id = table.Column<short>(type: "smallint", nullable: false),
                    modo = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    fijada_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    modo_cambiado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_instalacion", x => x.id);
                    table.CheckConstraint("ck_instalacion_una_sola_fila", "id = 1");
                });

            migrationBuilder.Sql("""
                ALTER TABLE nucleo.instalacion
                    ADD CONSTRAINT ck_instalacion_modo CHECK (modo IN ('Dedicada', 'Compartida'));

                CREATE FUNCTION nucleo.rechazar_borrar_instalacion() RETURNS trigger
                    LANGUAGE plpgsql
                    SET search_path = pg_catalog, pg_temp
                    AS $$
                    BEGIN
                        RAISE EXCEPTION 'El modo de instalación no se puede borrar (%); se cambia con el comando cambiar-modo-de-instalacion del Worker.', TG_OP
                            USING ERRCODE = 'insufficient_privilege';
                    END $$;
                CREATE TRIGGER instalacion_sin_borrar BEFORE DELETE ON nucleo.instalacion
                    FOR EACH ROW EXECUTE FUNCTION nucleo.rechazar_borrar_instalacion();
                CREATE TRIGGER instalacion_sin_vaciar BEFORE TRUNCATE ON nucleo.instalacion
                    FOR EACH STATEMENT EXECUTE FUNCTION nucleo.rechazar_borrar_instalacion();

                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'zurqen_app') THEN
                        GRANT SELECT, INSERT, UPDATE ON nucleo.instalacion TO zurqen_app;
                    END IF;
                END $$;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Solo en desarrollo: DROP TABLE no dispara los triggers de fila ni el de TRUNCATE.
            migrationBuilder.DropTable(
                name: "instalacion",
                schema: "nucleo");

            migrationBuilder.Sql("DROP FUNCTION IF EXISTS nucleo.rechazar_borrar_instalacion();");
        }
    }
}
