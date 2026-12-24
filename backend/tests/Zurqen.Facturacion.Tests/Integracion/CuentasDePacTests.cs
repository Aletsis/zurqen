using Microsoft.EntityFrameworkCore;
using Npgsql;
using Zurqen.Compartido.Dominio;
using Zurqen.Compartido.Infraestructura;
using Zurqen.Facturacion.Dominio.Pac;
using Zurqen.Facturacion.Infraestructura.Datos;
using Zurqen.Facturacion.Infraestructura.Pac;

namespace Zurqen.Facturacion.Tests.Integracion;

/// <summary>RF-FAC-10 y RNF-SEG-02: la cuenta del PAC de una empresa no se ve ni se cambia desde otra. Contra PostgreSQL real.</summary>
public sealed class CuentasDePacTests
{
    private static readonly string Cadena =
        Environment.GetEnvironmentVariable("ZURQEN_TEST_CS")
        ?? "Host=localhost;Database=zurqen_test;Username=zurqen_app;Password=zurqen_app_dev";

    private readonly Guid empresaA = Guid.CreateVersion7();
    private readonly Guid empresaB = Guid.CreateVersion7();

    private static FacturacionDbContext Contexto(Guid? empresaId)
    {
        var empresa = new EmpresaActual();
        if (empresaId is { } id)
        {
            empresa.Establecer(id);
        }

        return new FacturacionDbContext(FacturacionDbContext.Opciones(Cadena, empresa));
    }

    private static CuentaDePac Cuenta(string proveedor = "Simulado")
    {
        var cuenta = CuentaDePac.Crear(proveedor, AmbienteDelPac.Pruebas);
        cuenta.CambiarAcceso(FormaDeAcceso.UsuarioYContrasena, "ana", new SecretoCifrado(3, [1, 2, 3]));
        return cuenta;
    }

    private static async Task<Resultado> Guardar(Guid empresaId, Action<CuentasDePacRepositorioEf, IReadOnlyList<CuentaDePac>> cambio)
    {
        await using var db = Contexto(empresaId);
        var repositorio = new CuentasDePacRepositorioEf(db);
        cambio(repositorio, await repositorio.ListarParaCambiarAsync(default));
        return await new UnidadDeTrabajoEf(db.Transaccion).GuardarCambiosAsync(default);
    }

    [Fact]
    public async Task Se_lee_como_se_guardo_y_cambiar_de_PAC_deja_una_sola_activa()
    {
        Assert.True((await Guardar(empresaA, (r, _) => r.Agregar(Cuenta()))).EsExito);
        await using (var db = Contexto(empresaA))
        {
            var leida = (await new CuentasDePacRepositorioEf(db).ObtenerActivaAsync(default))!;
            Assert.Equal(
                ("Simulado", AmbienteDelPac.Pruebas, FormaDeAcceso.UsuarioYContrasena, "ana", 3),
                (leida.Proveedor, leida.Ambiente, leida.Acceso, leida.Usuario, leida.Secreto!.VersionDeLlave));
            Assert.Equal([1, 2, 3], leida.Secreto.Sobre);
        }

        Assert.True((await Guardar(empresaA, (r, guardadas) =>
        {
            guardadas[0].Desactivar();
            guardadas[0].OlvidarCredenciales();
            r.Agregar(Cuenta("Otro"));
        })).EsExito);

        await using var lectura = Contexto(empresaA);
        Assert.Equal("Otro", (await new CuentasDePacRepositorioEf(lectura).ObtenerActivaAsync(default))!.Proveedor);
        Assert.Null((await lectura.CuentasDePac.SingleAsync(c => !c.Activa)).Secreto);
        // Dos activas nunca.
        Assert.IsType<ErrorDeConflicto>((await Guardar(empresaA, (r, _) => r.Agregar(Cuenta()))).Error);
    }

    [Fact]
    public async Task Otra_empresa_no_la_ve_ni_la_cambia_ni_puede_crear_una_ajena()
    {
        await Guardar(empresaA, (r, _) => r.Agregar(Cuenta()));

        await using (var db = Contexto(empresaB))
        {
            Assert.Null(await new CuentasDePacRepositorioEf(db).ObtenerActivaAsync(default));
            Assert.Equal(0, await db.CuentasDePac.ExecuteUpdateAsync(s => s.SetProperty(c => c.Proveedor, "Otro")));
            var ajena = Cuenta();
            ajena.AsignarEmpresa(empresaA);
            db.CuentasDePac.Add(ajena);
            var error = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
            Assert.Equal(
                PostgresErrorCodes.InsufficientPrivilege, Assert.IsType<PostgresException>(error.InnerException).SqlState);
        }

        await using var sinEmpresa = Contexto(null);
        Assert.Equal(0, await sinEmpresa.CuentasDePac.CountAsync());
        Assert.Equal(1, await sinEmpresa.Database.SqlQueryRaw<int>("""
            SELECT count(*)::int AS "Value" FROM pg_class
            WHERE oid = 'facturacion.cuentas_de_pac'::regclass AND relrowsecurity AND relforcerowsecurity
            """).SingleAsync());
    }

    [Theory]
    [InlineData("secreto_sobre = NULL, secreto_version_de_llave = NULL", "ck_cuentas_de_pac_activa_con_secreto")]
    [InlineData("usuario = NULL", "ck_cuentas_de_pac_usuario")]
    [InlineData("motivo_de_pausa = 'x'", "ck_cuentas_de_pac_pausa")]
    public async Task La_base_rechaza_una_cuenta_incompleta(string cambio, string restriccion)
    {
        await Guardar(empresaA, (r, _) => r.Agregar(Cuenta()));
        await using var db = Contexto(empresaA);

#pragma warning disable EF1002 // «cambio» es un texto fijo de esta prueba, no un dato de fuera.
        var error = await Assert.ThrowsAsync<PostgresException>(() =>
            db.Database.ExecuteSqlRawAsync($"UPDATE facturacion.cuentas_de_pac SET {cambio}"));
#pragma warning restore EF1002

        Assert.Equal(restriccion, error.ConstraintName);
    }

    [Fact]
    public async Task No_se_borra()
    {
        await Guardar(empresaA, (r, _) => r.Agregar(Cuenta()));
        await using var db = Contexto(empresaA);

        var error = await Assert.ThrowsAsync<PostgresException>(() => db.CuentasDePac.ExecuteDeleteAsync());

        Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, error.SqlState);
    }
}
