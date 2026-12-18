using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zurqen.Nucleo.Infraestructura.Datos.Migraciones
{
    /// <inheritdoc />
    public partial class Sucursales : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "sucursales",
                schema: "nucleo",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    clave = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    nombre = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    codigo_postal = table.Column<string>(type: "character(5)", fixedLength: true, maxLength: 5, nullable: false),
                    activa = table.Column<bool>(type: "boolean", nullable: false),
                    creado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    empresa_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_sucursales", x => x.id);
                    table.ForeignKey(
                        name: "fk_sucursales_empresas_empresa_id",
                        column: x => x.empresa_id,
                        principalSchema: "nucleo",
                        principalTable: "empresas",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_sucursales_empresa_id_clave",
                schema: "nucleo",
                table: "sucursales",
                columns: new[] { "empresa_id", "clave" },
                unique: true);

            // RF-NUC-14 y S2, D10: las empresas que ya existen reciben su "Matriz" con el código postal de su domicilio
            // fiscal. FORCE aplica RLS también al dueño (el rol que migra), así que se suspende solo mientras se copian los
            // datos. El id es un UUID v7, como los que genera la aplicación: los listados siguen el orden de alta por id.
            migrationBuilder.Sql("""
                ALTER TABLE nucleo.empresas NO FORCE ROW LEVEL SECURITY;

                INSERT INTO nucleo.sucursales (id, empresa_id, clave, nombre, codigo_postal, activa, creado_en)
                SELECT encode(
                        set_bit(set_bit(overlay(
                            uuid_send(gen_random_uuid())
                            PLACING substring(int8send((extract(epoch FROM clock_timestamp()) * 1000)::bigint) FROM 3)
                            FROM 1 FOR 6), 52, 1), 53, 1),
                        'hex')::uuid,
                    e.id, 'MATRIZ', 'Matriz', e.codigo_postal, true, now()
                FROM nucleo.empresas e;

                ALTER TABLE nucleo.empresas FORCE ROW LEVEL SECURITY;
                """);

            // RNF-SEG-02: aislada por empresa como cualquier tabla de negocio. Una sucursal se desactiva, no se borra, por
            // eso no hay DELETE.
            migrationBuilder.Sql("""
                ALTER TABLE nucleo.sucursales ENABLE ROW LEVEL SECURITY;
                ALTER TABLE nucleo.sucursales FORCE ROW LEVEL SECURITY;
                CREATE POLICY aislamiento_empresa ON nucleo.sucursales
                    USING (empresa_id = public.app_empresa_actual())
                    WITH CHECK (empresa_id = public.app_empresa_actual());

                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'zurqen_app') THEN
                        GRANT SELECT, INSERT, UPDATE ON nucleo.sucursales TO zurqen_app;
                    END IF;
                END $$;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "sucursales",
                schema: "nucleo");
        }
    }
}
