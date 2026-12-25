using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zurqen.Facturacion.Infraestructura.Datos.Migraciones
{
    /// <inheritdoc />
    public partial class TextosDelPdf : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Lo ya emitido las mostraba.
            migrationBuilder.AddColumn<bool>(
                name: "con_observaciones",
                schema: "facturacion",
                table: "comprobantes",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<string>(
                name: "textos",
                schema: "facturacion",
                table: "comprobantes",
                type: "text",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "textos_del_pdf",
                schema: "facturacion",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    mostrar_observaciones = table.Column<bool>(type: "boolean", nullable: false),
                    de_contado_mostrar = table.Column<bool>(type: "boolean", nullable: false),
                    de_contado_texto = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    de_credito_mostrar = table.Column<bool>(type: "boolean", nullable: false),
                    de_credito_texto = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    fijo_mostrar = table.Column<bool>(type: "boolean", nullable: false),
                    fijo_texto = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    creado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    empresa_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_textos_del_pdf", x => x.id);
                    table.CheckConstraint("ck_textos_del_pdf_completos", "(NOT fijo_mostrar OR fijo_texto IS NOT NULL) AND (NOT de_contado_mostrar OR de_contado_texto IS NOT NULL) AND (NOT de_credito_mostrar OR de_credito_texto IS NOT NULL)");
                });

            migrationBuilder.CreateIndex(
                name: "ix_textos_del_pdf_empresa_id",
                schema: "facturacion",
                table: "textos_del_pdf",
                column: "empresa_id",
                unique: true);

            // RNF-SEG-02: aislada por empresa como cualquier tabla de negocio.
            migrationBuilder.Sql("""
                ALTER TABLE facturacion.textos_del_pdf ENABLE ROW LEVEL SECURITY;
                ALTER TABLE facturacion.textos_del_pdf FORCE ROW LEVEL SECURITY;
                CREATE POLICY aislamiento_empresa ON facturacion.textos_del_pdf
                    USING (empresa_id = public.app_empresa_actual())
                    WITH CHECK (empresa_id = public.app_empresa_actual());
                """);

            migrationBuilder.Sql("""
                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'zurqen_app') THEN
                        GRANT SELECT, INSERT, UPDATE ON facturacion.textos_del_pdf TO zurqen_app;
                    END IF;
                END $$;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "textos_del_pdf",
                schema: "facturacion");

            migrationBuilder.DropColumn(
                name: "con_observaciones",
                schema: "facturacion",
                table: "comprobantes");

            migrationBuilder.DropColumn(
                name: "textos",
                schema: "facturacion",
                table: "comprobantes");
        }
    }
}
