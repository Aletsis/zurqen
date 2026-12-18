using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zurqen.Comercial.Infraestructura.Datos.Migraciones
{
    /// <inheritdoc />
    public partial class Clientes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "comercial");

            migrationBuilder.CreateTable(
                name: "clientes",
                schema: "comercial",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    rfc = table.Column<string>(type: "character varying(13)", maxLength: 13, nullable: false),
                    nombre_fiscal = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    regimen_fiscal = table.Column<string>(type: "character(3)", fixedLength: true, maxLength: 3, nullable: false),
                    codigo_postal = table.Column<string>(type: "character(5)", fixedLength: true, maxLength: 5, nullable: false),
                    uso_cfdi = table.Column<string>(type: "character varying(4)", maxLength: 4, nullable: false),
                    correo = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: true),
                    telefono = table.Column<string>(type: "character(10)", fixedLength: true, maxLength: 10, nullable: true),
                    activo = table.Column<bool>(type: "boolean", nullable: false),
                    busqueda = table.Column<string>(type: "text", nullable: false),
                    creado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    empresa_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_clientes", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_clientes_empresa_id_id",
                schema: "comercial",
                table: "clientes",
                columns: new[] { "empresa_id", "id" });

            migrationBuilder.CreateIndex(
                name: "ix_clientes_empresa_id_rfc",
                schema: "comercial",
                table: "clientes",
                columns: new[] { "empresa_id", "rfc" },
                unique: true,
                filter: "activo");

            // RNF-SEG-02: aislada por empresa como cualquier tabla de negocio. Un cliente se da de baja, no se borra, por eso
            // no hay DELETE.
            migrationBuilder.Sql("""
                ALTER TABLE comercial.clientes ENABLE ROW LEVEL SECURITY;
                ALTER TABLE comercial.clientes FORCE ROW LEVEL SECURITY;
                CREATE POLICY aislamiento_empresa ON comercial.clientes
                    USING (empresa_id = public.app_empresa_actual())
                    WITH CHECK (empresa_id = public.app_empresa_actual());

                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'zurqen_app') THEN
                        GRANT USAGE ON SCHEMA comercial TO zurqen_app;
                        GRANT SELECT, INSERT, UPDATE ON comercial.clientes TO zurqen_app;
                    END IF;
                END $$;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "clientes",
                schema: "comercial");
        }
    }
}
