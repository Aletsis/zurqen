using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zurqen.Nucleo.Infraestructura.Datos.Migraciones
{
    /// <inheritdoc />
    public partial class PermisosDeFuncion : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "permisos_de_funcion",
                schema: "nucleo",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    funcion_id = table.Column<Guid>(type: "uuid", nullable: false),
                    permiso = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    concedido = table.Column<bool>(type: "boolean", nullable: false),
                    creado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    empresa_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_permisos_de_funcion", x => x.id);
                    table.ForeignKey(
                        name: "fk_permisos_de_funcion_funciones_empresa_id_funcion_id",
                        columns: x => new { x.empresa_id, x.funcion_id },
                        principalSchema: "nucleo",
                        principalTable: "funciones",
                        principalColumns: new[] { "empresa_id", "id" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_permisos_de_funcion_empresa_id_funcion_id",
                schema: "nucleo",
                table: "permisos_de_funcion",
                columns: new[] { "empresa_id", "funcion_id" });

            migrationBuilder.CreateIndex(
                name: "ix_permisos_de_funcion_funcion_id_permiso",
                schema: "nucleo",
                table: "permisos_de_funcion",
                columns: new[] { "funcion_id", "permiso" },
                unique: true);

            // RF-NUC-03 y RNF-SEG-02: aislada por empresa como cualquier tabla de negocio. Solo guarda lo que difiere de
            // la plantilla de cada función.
            migrationBuilder.Sql("""
                ALTER TABLE nucleo.permisos_de_funcion ENABLE ROW LEVEL SECURITY;
                ALTER TABLE nucleo.permisos_de_funcion FORCE ROW LEVEL SECURITY;
                CREATE POLICY aislamiento_empresa ON nucleo.permisos_de_funcion
                    USING (empresa_id = public.app_empresa_actual())
                    WITH CHECK (empresa_id = public.app_empresa_actual());

                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'zurqen_app') THEN
                        GRANT SELECT, INSERT, UPDATE, DELETE ON nucleo.permisos_de_funcion TO zurqen_app;
                    END IF;
                END $$;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "permisos_de_funcion",
                schema: "nucleo");
        }
    }
}
