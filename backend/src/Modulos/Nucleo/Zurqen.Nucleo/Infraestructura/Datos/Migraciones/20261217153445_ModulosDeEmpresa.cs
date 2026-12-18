using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zurqen.Nucleo.Infraestructura.Datos.Migraciones
{
    /// <inheritdoc />
    public partial class ModulosDeEmpresa : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "modulos_de_empresa",
                schema: "nucleo",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    clave = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    activo = table.Column<bool>(type: "boolean", nullable: false),
                    activado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    activado_por = table.Column<Guid>(type: "uuid", nullable: true),
                    desactivado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    desactivado_por = table.Column<Guid>(type: "uuid", nullable: true),
                    creado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    empresa_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_modulos_de_empresa", x => x.id);
                    table.ForeignKey(
                        name: "fk_modulos_de_empresa_empresas_empresa_id",
                        column: x => x.empresa_id,
                        principalSchema: "nucleo",
                        principalTable: "empresas",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_modulos_de_empresa_empresa_id_clave",
                schema: "nucleo",
                table: "modulos_de_empresa",
                columns: new[] { "empresa_id", "clave" },
                unique: true);

            // RF-NUC-13 y RNF-SEG-02: aislada por empresa como cualquier tabla de negocio. Sin fila, el módulo está
            // inactivo; desactivar solo cambia la fila, por eso no hay DELETE.
            migrationBuilder.Sql("""
                ALTER TABLE nucleo.modulos_de_empresa ENABLE ROW LEVEL SECURITY;
                ALTER TABLE nucleo.modulos_de_empresa FORCE ROW LEVEL SECURITY;
                CREATE POLICY aislamiento_empresa ON nucleo.modulos_de_empresa
                    USING (empresa_id = public.app_empresa_actual())
                    WITH CHECK (empresa_id = public.app_empresa_actual());

                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'zurqen_app') THEN
                        GRANT SELECT, INSERT, UPDATE ON nucleo.modulos_de_empresa TO zurqen_app;
                    END IF;
                END $$;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "modulos_de_empresa",
                schema: "nucleo");
        }
    }
}
