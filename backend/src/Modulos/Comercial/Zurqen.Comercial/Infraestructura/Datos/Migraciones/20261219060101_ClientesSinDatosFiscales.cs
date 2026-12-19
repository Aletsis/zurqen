using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zurqen.Comercial.Infraestructura.Datos.Migraciones
{
    /// <inheritdoc />
    public partial class ClientesSinDatosFiscales : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "uso_cfdi",
                schema: "comercial",
                table: "clientes",
                type: "character varying(4)",
                maxLength: 4,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(4)",
                oldMaxLength: 4);

            migrationBuilder.AlterColumn<string>(
                name: "rfc",
                schema: "comercial",
                table: "clientes",
                type: "character varying(13)",
                maxLength: 13,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(13)",
                oldMaxLength: 13);

            migrationBuilder.AlterColumn<string>(
                name: "regimen_fiscal",
                schema: "comercial",
                table: "clientes",
                type: "character(3)",
                fixedLength: true,
                maxLength: 3,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character(3)",
                oldFixedLength: true,
                oldMaxLength: 3);

            migrationBuilder.AlterColumn<string>(
                name: "nombre_fiscal",
                schema: "comercial",
                table: "clientes",
                type: "character varying(300)",
                maxLength: 300,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(300)",
                oldMaxLength: 300);

            migrationBuilder.AlterColumn<string>(
                name: "codigo_postal",
                schema: "comercial",
                table: "clientes",
                type: "character(5)",
                fixedLength: true,
                maxLength: 5,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character(5)",
                oldFixedLength: true,
                oldMaxLength: 5);

            migrationBuilder.AddColumn<string>(
                name: "nombre",
                schema: "comercial",
                table: "clientes",
                type: "character varying(300)",
                maxLength: 300,
                nullable: false,
                defaultValue: "");

            // RF-COM-01: a los clientes que ya existen se les conoce por su nombre fiscal. FORCE aplica RLS también al dueño (el
            // rol que migra), así que se suspende solo mientras se llenan. Su texto de búsqueda ya incluye ese nombre.
            migrationBuilder.Sql("""
                ALTER TABLE comercial.clientes NO FORCE ROW LEVEL SECURITY;
                UPDATE comercial.clientes SET nombre = nombre_fiscal;
                ALTER TABLE comercial.clientes FORCE ROW LEVEL SECURITY;

                ALTER TABLE comercial.clientes ALTER COLUMN nombre DROP DEFAULT;
                """);

            migrationBuilder.AddCheckConstraint(
                name: "ck_clientes_datos_fiscales_completos",
                schema: "comercial",
                table: "clientes",
                sql: "num_nulls(rfc, nombre_fiscal, regimen_fiscal, codigo_postal, uso_cfdi) IN (0, 5)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_clientes_datos_fiscales_completos",
                schema: "comercial",
                table: "clientes");

            migrationBuilder.DropColumn(
                name: "nombre",
                schema: "comercial",
                table: "clientes");

            migrationBuilder.AlterColumn<string>(
                name: "uso_cfdi",
                schema: "comercial",
                table: "clientes",
                type: "character varying(4)",
                maxLength: 4,
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "character varying(4)",
                oldMaxLength: 4,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "rfc",
                schema: "comercial",
                table: "clientes",
                type: "character varying(13)",
                maxLength: 13,
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "character varying(13)",
                oldMaxLength: 13,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "regimen_fiscal",
                schema: "comercial",
                table: "clientes",
                type: "character(3)",
                fixedLength: true,
                maxLength: 3,
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "character(3)",
                oldFixedLength: true,
                oldMaxLength: 3,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "nombre_fiscal",
                schema: "comercial",
                table: "clientes",
                type: "character varying(300)",
                maxLength: 300,
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "character varying(300)",
                oldMaxLength: 300,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "codigo_postal",
                schema: "comercial",
                table: "clientes",
                type: "character(5)",
                fixedLength: true,
                maxLength: 5,
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "character(5)",
                oldFixedLength: true,
                oldMaxLength: 5,
                oldNullable: true);
        }
    }
}
