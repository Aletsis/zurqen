using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zurqen.Comercial.Infraestructura.Datos.Migraciones
{
    /// <inheritdoc />
    public partial class Productos : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "productos",
                schema: "comercial",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    descripcion = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    numero_identificacion = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    clave_prod_serv = table.Column<string>(type: "character(8)", fixedLength: true, maxLength: 8, nullable: false),
                    clave_unidad = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    precio_unitario = table.Column<decimal>(type: "numeric(18,6)", precision: 18, scale: 6, nullable: false),
                    objeto_imp = table.Column<string>(type: "character(2)", fixedLength: true, maxLength: 2, nullable: false),
                    iva = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true),
                    activo = table.Column<bool>(type: "boolean", nullable: false),
                    busqueda = table.Column<string>(type: "text", nullable: false),
                    creado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    empresa_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_productos", x => x.id);
                    table.CheckConstraint("ck_productos_iva_segun_objeto", "(objeto_imp = '02') = (iva IS NOT NULL)");
                    table.CheckConstraint("ck_productos_precio_positivo", "precio_unitario > 0");
                });

            migrationBuilder.CreateIndex(
                name: "ix_productos_empresa_id_id",
                schema: "comercial",
                table: "productos",
                columns: new[] { "empresa_id", "id" });

            // RNF-SEG-02: cada empresa ve y cambia solo sus productos. Se desactivan, nunca se borran.
            migrationBuilder.Sql("""
                ALTER TABLE comercial.productos ENABLE ROW LEVEL SECURITY;
                ALTER TABLE comercial.productos FORCE ROW LEVEL SECURITY;
                CREATE POLICY aislamiento_empresa ON comercial.productos
                    USING (empresa_id = public.app_empresa_actual())
                    WITH CHECK (empresa_id = public.app_empresa_actual());

                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'zurqen_app') THEN
                        GRANT SELECT, INSERT, UPDATE ON comercial.productos TO zurqen_app;
                    END IF;
                END $$;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "productos",
                schema: "comercial");
        }
    }
}
