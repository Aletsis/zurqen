using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zurqen.Nucleo.Infraestructura.Datos.Migraciones
{
    /// <summary>
    /// S1 · PR 10 (RF-NUC-11): apellidos de la persona, número de empleado por empresa (único contando a las
    /// desactivadas) y el ajuste "El número de empleado es obligatorio", apagado. Las personas que ya existían conservan
    /// su nombre completo en "nombre" y el apellido paterno vacío hasta que alguien lo capture. Las tablas ya tienen RLS y
    /// sus permisos para zurqen_app, que cubren las columnas nuevas.
    /// </summary>
    public partial class DatosDePersonas : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "apellido_materno",
                schema: "nucleo",
                table: "usuarios",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "apellido_paterno",
                schema: "nucleo",
                table: "usuarios",
                type: "character varying(100)",
                maxLength: 100,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "numero_de_empleado",
                schema: "nucleo",
                table: "membresias",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "numero_de_empleado_obligatorio",
                schema: "nucleo",
                table: "empresas",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateIndex(
                name: "ix_membresias_empresa_id_numero_de_empleado",
                schema: "nucleo",
                table: "membresias",
                columns: new[] { "empresa_id", "numero_de_empleado" },
                unique: true);

            // Los valores por omisión solo sirven para las filas que ya existían: ZURQEN siempre manda estos datos.
            migrationBuilder.Sql("""
                ALTER TABLE nucleo.usuarios ALTER COLUMN apellido_paterno DROP DEFAULT;
                ALTER TABLE nucleo.empresas ALTER COLUMN numero_de_empleado_obligatorio DROP DEFAULT;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_membresias_empresa_id_numero_de_empleado",
                schema: "nucleo",
                table: "membresias");

            migrationBuilder.DropColumn(
                name: "apellido_materno",
                schema: "nucleo",
                table: "usuarios");

            migrationBuilder.DropColumn(
                name: "apellido_paterno",
                schema: "nucleo",
                table: "usuarios");

            migrationBuilder.DropColumn(
                name: "numero_de_empleado",
                schema: "nucleo",
                table: "membresias");

            migrationBuilder.DropColumn(
                name: "numero_de_empleado_obligatorio",
                schema: "nucleo",
                table: "empresas");
        }
    }
}
