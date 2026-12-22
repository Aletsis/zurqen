using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zurqen.Nucleo.Infraestructura.Datos.Migraciones
{
    /// <inheritdoc />
    public partial class DireccionesDeEmpresaYSucursales : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "direccion_calle",
                schema: "nucleo",
                table: "sucursales",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "direccion_colonia",
                schema: "nucleo",
                table: "sucursales",
                type: "character varying(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "direccion_estado",
                schema: "nucleo",
                table: "sucursales",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "direccion_municipio",
                schema: "nucleo",
                table: "sucursales",
                type: "character varying(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "direccion_numero_exterior",
                schema: "nucleo",
                table: "sucursales",
                type: "character varying(55)",
                maxLength: 55,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "direccion_numero_interior",
                schema: "nucleo",
                table: "sucursales",
                type: "character varying(55)",
                maxLength: 55,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "domicilio_calle",
                schema: "nucleo",
                table: "empresas",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "domicilio_colonia",
                schema: "nucleo",
                table: "empresas",
                type: "character varying(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "domicilio_estado",
                schema: "nucleo",
                table: "empresas",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "domicilio_municipio",
                schema: "nucleo",
                table: "empresas",
                type: "character varying(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "domicilio_numero_exterior",
                schema: "nucleo",
                table: "empresas",
                type: "character varying(55)",
                maxLength: 55,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "domicilio_numero_interior",
                schema: "nucleo",
                table: "empresas",
                type: "character varying(55)",
                maxLength: 55,
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_sucursales_direccion_completa",
                schema: "nucleo",
                table: "sucursales",
                sql: "num_nulls(direccion_calle, direccion_numero_exterior, direccion_colonia, direccion_municipio, direccion_estado) IN (0, 5) AND (direccion_calle IS NOT NULL OR direccion_numero_interior IS NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_empresas_domicilio_completo",
                schema: "nucleo",
                table: "empresas",
                sql: "num_nulls(domicilio_calle, domicilio_numero_exterior, domicilio_colonia, domicilio_municipio, domicilio_estado) IN (0, 5) AND (domicilio_calle IS NOT NULL OR domicilio_numero_interior IS NULL)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_sucursales_direccion_completa",
                schema: "nucleo",
                table: "sucursales");

            migrationBuilder.DropCheckConstraint(
                name: "ck_empresas_domicilio_completo",
                schema: "nucleo",
                table: "empresas");

            migrationBuilder.DropColumn(
                name: "direccion_calle",
                schema: "nucleo",
                table: "sucursales");

            migrationBuilder.DropColumn(
                name: "direccion_colonia",
                schema: "nucleo",
                table: "sucursales");

            migrationBuilder.DropColumn(
                name: "direccion_estado",
                schema: "nucleo",
                table: "sucursales");

            migrationBuilder.DropColumn(
                name: "direccion_municipio",
                schema: "nucleo",
                table: "sucursales");

            migrationBuilder.DropColumn(
                name: "direccion_numero_exterior",
                schema: "nucleo",
                table: "sucursales");

            migrationBuilder.DropColumn(
                name: "direccion_numero_interior",
                schema: "nucleo",
                table: "sucursales");

            migrationBuilder.DropColumn(
                name: "domicilio_calle",
                schema: "nucleo",
                table: "empresas");

            migrationBuilder.DropColumn(
                name: "domicilio_colonia",
                schema: "nucleo",
                table: "empresas");

            migrationBuilder.DropColumn(
                name: "domicilio_estado",
                schema: "nucleo",
                table: "empresas");

            migrationBuilder.DropColumn(
                name: "domicilio_municipio",
                schema: "nucleo",
                table: "empresas");

            migrationBuilder.DropColumn(
                name: "domicilio_numero_exterior",
                schema: "nucleo",
                table: "empresas");

            migrationBuilder.DropColumn(
                name: "domicilio_numero_interior",
                schema: "nucleo",
                table: "empresas");
        }
    }
}
