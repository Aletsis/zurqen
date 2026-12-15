using Microsoft.EntityFrameworkCore;
using Zurqen.Compartido.Infraestructura;
using Zurqen.Nucleo.Dominio.Empresas;
using Zurqen.Nucleo.Infraestructura.Datos;

namespace Zurqen.Nucleo.Tests.Soporte;

/// <summary>
/// Acceso a la base zurqen_test con el rol de la app (sin BYPASSRLS): así una fuga entre empresas
/// haría fallar las pruebas en lugar de quedar oculta.
/// </summary>
internal static class BaseDePruebas
{
    public static readonly string ConnectionString =
        Environment.GetEnvironmentVariable("ZURQEN_TEST_CS")
        ?? "Host=localhost;Database=zurqen_test;Username=zurqen_app;Password=zurqen_app_dev";

    public static NucleoDbContext Contexto(Guid? empresaId)
    {
        var empresa = new EmpresaActual();
        if (empresaId is { } id)
        {
            empresa.Establecer(id);
        }

        var builder = new DbContextOptionsBuilder<NucleoDbContext>();
        builder.UsarZurqen(ConnectionString, empresa, NucleoDbContext.Esquema);
        return new NucleoDbContext(builder.Options);
    }

    /// <summary>Da de alta una empresa nueva dentro de su propio contexto (RLS exige que sea la activa).</summary>
    public static async Task<Guid> CrearEmpresa()
    {
        var empresa = new Empresa(RfcAleatorio(), "EMPRESA DE PRUEBA", "626", "06600");
        await using var db = Contexto(empresa.Id);
        db.Empresas.Add(empresa);
        await db.SaveChangesAsync();
        return empresa.Id;
    }

    private static string RfcAleatorio() => "TST" + Guid.NewGuid().ToString("N")[..9].ToUpperInvariant();
}
