using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zurqen.Nucleo.Infraestructura.Datos.Migraciones
{
    /// <inheritdoc />
    public partial class Certificados : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "certificados",
                schema: "nucleo",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tipo = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    numero = table.Column<string>(type: "character(20)", fixedLength: true, maxLength: 20, nullable: false),
                    rfc = table.Column<string>(type: "character varying(13)", maxLength: 13, nullable: false),
                    vigente_desde = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    vigente_hasta = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    contenido = table.Column<byte[]>(type: "bytea", nullable: false),
                    llave_privada_version_de_llave = table.Column<int>(type: "integer", nullable: false),
                    llave_privada_sobre = table.Column<byte[]>(type: "bytea", nullable: false),
                    contrasena_version_de_llave = table.Column<int>(type: "integer", nullable: false),
                    contrasena_sobre = table.Column<byte[]>(type: "bytea", nullable: false),
                    activo = table.Column<bool>(type: "boolean", nullable: false),
                    creado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    empresa_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_certificados", x => x.id);
                    table.ForeignKey(
                        name: "fk_certificados_empresas_empresa_id",
                        column: x => x.empresa_id,
                        principalSchema: "nucleo",
                        principalTable: "empresas",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_certificados_empresa_id_tipo",
                schema: "nucleo",
                table: "certificados",
                columns: new[] { "empresa_id", "tipo" },
                unique: true,
                filter: "activo");

            // RNF-SEG-02: aislada por empresa como cualquier tabla de negocio. Un certificado no se edita ni se borra: lo
            // único que cambia es si está activo, y los reemplazados se conservan para auditoría (RF-NUC-07).
            migrationBuilder.Sql("""
                ALTER TABLE nucleo.certificados ENABLE ROW LEVEL SECURITY;
                ALTER TABLE nucleo.certificados FORCE ROW LEVEL SECURITY;
                CREATE POLICY aislamiento_empresa ON nucleo.certificados
                    USING (empresa_id = public.app_empresa_actual())
                    WITH CHECK (empresa_id = public.app_empresa_actual());

                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'zurqen_app') THEN
                        GRANT SELECT, INSERT, UPDATE (activo) ON nucleo.certificados TO zurqen_app;
                    END IF;
                END $$;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "certificados",
                schema: "nucleo");
        }
    }
}
