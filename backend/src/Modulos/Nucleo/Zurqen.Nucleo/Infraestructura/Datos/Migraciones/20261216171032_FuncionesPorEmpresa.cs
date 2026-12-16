using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zurqen.Nucleo.Infraestructura.Datos.Migraciones
{
    /// <inheritdoc />
    public partial class FuncionesPorEmpresa : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "funciones",
                schema: "nucleo",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    nombre = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    plantilla = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    segundo_factor_obligatorio = table.Column<bool>(type: "boolean", nullable: false),
                    creado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    empresa_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_funciones", x => x.id);
                    table.UniqueConstraint("ak_funciones_empresa_id_id", x => new { x.empresa_id, x.id });
                    table.ForeignKey(
                        name: "fk_funciones_empresas_empresa_id",
                        column: x => x.empresa_id,
                        principalSchema: "nucleo",
                        principalTable: "empresas",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "funciones_de_membresia",
                schema: "nucleo",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    membresia_id = table.Column<Guid>(type: "uuid", nullable: false),
                    funcion_id = table.Column<Guid>(type: "uuid", nullable: false),
                    creado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    empresa_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_funciones_de_membresia", x => x.id);
                    table.ForeignKey(
                        name: "fk_funciones_de_membresia_funciones_empresa_id_funcion_id",
                        columns: x => new { x.empresa_id, x.funcion_id },
                        principalSchema: "nucleo",
                        principalTable: "funciones",
                        principalColumns: new[] { "empresa_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_funciones_de_membresia_membresias_membresia_id",
                        column: x => x.membresia_id,
                        principalSchema: "nucleo",
                        principalTable: "membresias",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_funciones_empresa_id_direccion",
                schema: "nucleo",
                table: "funciones",
                column: "empresa_id",
                unique: true,
                filter: "plantilla = 'Direccion'");

            migrationBuilder.CreateIndex(
                name: "ix_funciones_empresa_id_nombre",
                schema: "nucleo",
                table: "funciones",
                columns: new[] { "empresa_id", "nombre" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_funciones_de_membresia_empresa_id_funcion_id",
                schema: "nucleo",
                table: "funciones_de_membresia",
                columns: new[] { "empresa_id", "funcion_id" });

            migrationBuilder.CreateIndex(
                name: "ix_funciones_de_membresia_membresia_id_funcion_id",
                schema: "nucleo",
                table: "funciones_de_membresia",
                columns: new[] { "membresia_id", "funcion_id" },
                unique: true);

            // RF-NUC-03 (S1 D4): cada empresa define sus funciones y nace con las tres de sistema. Las membresías
            // existentes pasan de los nombres en membresias.funciones a filas que apuntan a esas funciones. FORCE aplica
            // RLS también al dueño (el rol que migra), así que se suspende solo mientras se copian los datos.
            migrationBuilder.Sql("""
                ALTER TABLE nucleo.empresas NO FORCE ROW LEVEL SECURITY;
                ALTER TABLE nucleo.membresias NO FORCE ROW LEVEL SECURITY;

                INSERT INTO nucleo.funciones (id, empresa_id, nombre, plantilla, segundo_factor_obligatorio, creado_en)
                SELECT gen_random_uuid(), e.id, f.nombre, f.plantilla, f.plantilla = 'Direccion', now()
                FROM nucleo.empresas e
                CROSS JOIN (VALUES ('Ventas', 'Ventas'), ('Administración', 'Administracion'), ('Dirección', 'Direccion'))
                    AS f (nombre, plantilla);

                INSERT INTO nucleo.funciones_de_membresia (id, empresa_id, membresia_id, funcion_id, creado_en)
                SELECT gen_random_uuid(), m.empresa_id, m.id, f.id, now()
                FROM nucleo.membresias m
                CROSS JOIN LATERAL unnest(m.funciones) AS asignada (plantilla)
                JOIN nucleo.funciones f ON f.empresa_id = m.empresa_id AND f.plantilla = asignada.plantilla;

                ALTER TABLE nucleo.empresas FORCE ROW LEVEL SECURITY;
                ALTER TABLE nucleo.membresias FORCE ROW LEVEL SECURITY;
                """);

            migrationBuilder.DropColumn(
                name: "funciones",
                schema: "nucleo",
                table: "membresias");

            // RNF-SEG-02: aisladas por empresa como cualquier tabla de negocio. Las funciones de una membresía en otra
            // empresa no se ven aunque la membresía sí (lectura_propia): para elegir empresa basta la membresía.
            migrationBuilder.Sql("""
                ALTER TABLE nucleo.funciones ENABLE ROW LEVEL SECURITY;
                ALTER TABLE nucleo.funciones FORCE ROW LEVEL SECURITY;
                CREATE POLICY aislamiento_empresa ON nucleo.funciones
                    USING (empresa_id = public.app_empresa_actual())
                    WITH CHECK (empresa_id = public.app_empresa_actual());

                ALTER TABLE nucleo.funciones_de_membresia ENABLE ROW LEVEL SECURITY;
                ALTER TABLE nucleo.funciones_de_membresia FORCE ROW LEVEL SECURITY;
                CREATE POLICY aislamiento_empresa ON nucleo.funciones_de_membresia
                    USING (empresa_id = public.app_empresa_actual())
                    WITH CHECK (empresa_id = public.app_empresa_actual());

                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'zurqen_app') THEN
                        GRANT SELECT, INSERT, UPDATE, DELETE ON nucleo.funciones TO zurqen_app;
                        GRANT SELECT, INSERT, UPDATE, DELETE ON nucleo.funciones_de_membresia TO zurqen_app;
                    END IF;
                END $$;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string[]>(
                name: "funciones",
                schema: "nucleo",
                table: "membresias",
                type: "text[]",
                nullable: false,
                defaultValue: new string[0]);

            // Regresa a los nombres de plantilla; una función sin plantilla no tiene equivalente y se pierde.
            migrationBuilder.Sql("""
                ALTER TABLE nucleo.membresias NO FORCE ROW LEVEL SECURITY;
                ALTER TABLE nucleo.funciones NO FORCE ROW LEVEL SECURITY;
                ALTER TABLE nucleo.funciones_de_membresia NO FORCE ROW LEVEL SECURITY;
                UPDATE nucleo.membresias m SET funciones = coalesce((
                    SELECT array_agg(DISTINCT f.plantilla ORDER BY f.plantilla)
                    FROM nucleo.funciones_de_membresia fm
                    JOIN nucleo.funciones f ON f.id = fm.funcion_id
                    WHERE fm.membresia_id = m.id AND f.plantilla IS NOT NULL), '{}');
                ALTER TABLE nucleo.membresias FORCE ROW LEVEL SECURITY;
                """);

            migrationBuilder.DropTable(
                name: "funciones_de_membresia",
                schema: "nucleo");

            migrationBuilder.DropTable(
                name: "funciones",
                schema: "nucleo");
        }
    }
}
