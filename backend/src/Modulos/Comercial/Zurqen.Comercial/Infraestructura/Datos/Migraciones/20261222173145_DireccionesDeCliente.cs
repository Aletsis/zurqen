using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zurqen.Comercial.Infraestructura.Datos.Migraciones
{
    /// <inheritdoc />
    public partial class DireccionesDeCliente : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "direccion_predeterminada_id",
                schema: "comercial",
                table: "clientes",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "domicilio_calle",
                schema: "comercial",
                table: "clientes",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "domicilio_colonia",
                schema: "comercial",
                table: "clientes",
                type: "character varying(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "domicilio_estado",
                schema: "comercial",
                table: "clientes",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "domicilio_municipio",
                schema: "comercial",
                table: "clientes",
                type: "character varying(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "domicilio_numero_exterior",
                schema: "comercial",
                table: "clientes",
                type: "character varying(55)",
                maxLength: 55,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "domicilio_numero_interior",
                schema: "comercial",
                table: "clientes",
                type: "character varying(55)",
                maxLength: 55,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "direcciones_de_cliente",
                schema: "comercial",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    cliente_id = table.Column<Guid>(type: "uuid", nullable: false),
                    nombre = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    calle = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    numero_exterior = table.Column<string>(type: "character varying(55)", maxLength: 55, nullable: false),
                    numero_interior = table.Column<string>(type: "character varying(55)", maxLength: 55, nullable: true),
                    colonia = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    codigo_postal = table.Column<string>(type: "character(5)", fixedLength: true, maxLength: 5, nullable: false),
                    municipio = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    estado = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    referencias = table.Column<string>(type: "character varying(250)", maxLength: 250, nullable: true),
                    recibe = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    telefono = table.Column<string>(type: "character(10)", fixedLength: true, maxLength: 10, nullable: true),
                    para_entrega = table.Column<bool>(type: "boolean", nullable: false),
                    para_servicio = table.Column<bool>(type: "boolean", nullable: false),
                    activa = table.Column<bool>(type: "boolean", nullable: false),
                    creado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    empresa_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_direcciones_de_cliente", x => x.id);
                    table.CheckConstraint("ck_direcciones_de_cliente_con_uso", "para_entrega OR para_servicio");
                    table.ForeignKey(
                        name: "fk_direcciones_de_cliente_clientes_cliente_id",
                        column: x => x.cliente_id,
                        principalSchema: "comercial",
                        principalTable: "clientes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.AddCheckConstraint(
                name: "ck_clientes_domicilio_fiscal_completo",
                schema: "comercial",
                table: "clientes",
                sql: "num_nulls(domicilio_calle, domicilio_numero_exterior, domicilio_colonia, domicilio_municipio, domicilio_estado) IN (0, 5) AND (domicilio_calle IS NULL OR rfc IS NOT NULL) AND (domicilio_calle IS NOT NULL OR domicilio_numero_interior IS NULL)");

            migrationBuilder.CreateIndex(
                name: "ix_direcciones_de_cliente_cliente_id",
                schema: "comercial",
                table: "direcciones_de_cliente",
                column: "cliente_id");

            migrationBuilder.CreateIndex(
                name: "ix_direcciones_de_cliente_empresa_id_cliente_id_id",
                schema: "comercial",
                table: "direcciones_de_cliente",
                columns: new[] { "empresa_id", "cliente_id", "id" });

            // RNF-SEG-02: cada empresa ve y cambia solo sus direcciones. Se desactivan, nunca se borran.
            migrationBuilder.Sql("""
                ALTER TABLE comercial.direcciones_de_cliente ENABLE ROW LEVEL SECURITY;
                ALTER TABLE comercial.direcciones_de_cliente FORCE ROW LEVEL SECURITY;
                CREATE POLICY aislamiento_empresa ON comercial.direcciones_de_cliente
                    USING (empresa_id = public.app_empresa_actual())
                    WITH CHECK (empresa_id = public.app_empresa_actual());

                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'zurqen_app') THEN
                        GRANT SELECT, INSERT, UPDATE ON comercial.direcciones_de_cliente TO zurqen_app;
                    END IF;
                END $$;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "direcciones_de_cliente",
                schema: "comercial");

            migrationBuilder.DropCheckConstraint(
                name: "ck_clientes_domicilio_fiscal_completo",
                schema: "comercial",
                table: "clientes");

            migrationBuilder.DropColumn(
                name: "direccion_predeterminada_id",
                schema: "comercial",
                table: "clientes");

            migrationBuilder.DropColumn(
                name: "domicilio_calle",
                schema: "comercial",
                table: "clientes");

            migrationBuilder.DropColumn(
                name: "domicilio_colonia",
                schema: "comercial",
                table: "clientes");

            migrationBuilder.DropColumn(
                name: "domicilio_estado",
                schema: "comercial",
                table: "clientes");

            migrationBuilder.DropColumn(
                name: "domicilio_municipio",
                schema: "comercial",
                table: "clientes");

            migrationBuilder.DropColumn(
                name: "domicilio_numero_exterior",
                schema: "comercial",
                table: "clientes");

            migrationBuilder.DropColumn(
                name: "domicilio_numero_interior",
                schema: "comercial",
                table: "clientes");
        }
    }
}
