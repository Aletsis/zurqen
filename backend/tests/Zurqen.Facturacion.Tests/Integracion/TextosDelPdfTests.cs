using Microsoft.EntityFrameworkCore;
using Npgsql;
using Zurqen.Compartido.Dominio;
using Zurqen.Compartido.Infraestructura;
using Zurqen.Facturacion.Dominio.Textos;
using Zurqen.Facturacion.Infraestructura.Datos;
using Zurqen.Facturacion.Infraestructura.Textos;

namespace Zurqen.Facturacion.Tests.Integracion;

/// <summary>RF-FAC-13 y RNF-SEG-02: los textos de una empresa no se ven ni se cambian desde otra. Contra PostgreSQL real.</summary>
public sealed class TextosDelPdfTests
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

    private static TextosDelPdf Textos(string fijo = "Gracias")
    {
        var textos = TextosDelPdf.Crear();
        textos.Cambiar(false, new(true, fijo), new(false, "Guardado"), TextoDelPdf.Ninguno);
        return textos;
    }

    private static async Task<Resultado> Agregar(Guid empresaId, TextosDelPdf textos)
    {
        await using var db = Contexto(empresaId);
        new TextosDelPdfRepositorioEf(db).Agregar(textos);
        return await new UnidadDeTrabajoEf(db.Transaccion).GuardarCambiosAsync(default);
    }

    [Fact]
    public async Task Se_leen_como_se_guardaron_se_cambian_y_hay_unos_por_empresa()
    {
        Assert.True((await Agregar(empresaA, Textos())).EsExito);
        await using (var db = Contexto(empresaA))
        {
            var leidos = (await new TextosDelPdfRepositorioEf(db).ObtenerAsync(default))!;
            Assert.Equal(
                (false, new TextoDelPdf(true, "Gracias"), new TextoDelPdf(false, "Guardado"), TextoDelPdf.Ninguno),
                (leidos.MostrarObservaciones, leidos.Fijo, leidos.DeContado, leidos.DeCredito));
            leidos.Cambiar(true, TextoDelPdf.Ninguno, TextoDelPdf.Ninguno, new(true, "30 días"));
            Assert.True((await new UnidadDeTrabajoEf(db.Transaccion).GuardarCambiosAsync(default)).EsExito);
        }

        await using var lectura = Contexto(empresaA);
        var cambiados = (await new TextosDelPdfRepositorioEf(lectura).ObtenerAsync(default))!;
        Assert.Equal((true, null, "30 días"), (cambiados.MostrarObservaciones, cambiados.Fijo.Texto, cambiados.DeCredito.Texto));
        Assert.IsType<ErrorDeConflicto>((await Agregar(empresaA, Textos())).Error);
    }

    [Fact]
    public async Task Otra_empresa_no_los_ve_ni_los_cambia_ni_puede_crear_unos_ajenos()
    {
        await Agregar(empresaA, Textos());

        await using (var db = Contexto(empresaB))
        {
            Assert.Null(await new TextosDelPdfRepositorioEf(db).ObtenerAsync(default));
            Assert.Equal(0, await db.TextosDelPdf.ExecuteUpdateAsync(s => s.SetProperty(t => t.MostrarObservaciones, true)));
            var ajenos = Textos();
            ajenos.AsignarEmpresa(empresaA);
            db.TextosDelPdf.Add(ajenos);
            var error = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
            Assert.Equal(
                PostgresErrorCodes.InsufficientPrivilege, Assert.IsType<PostgresException>(error.InnerException).SqlState);
        }

        await using var sinEmpresa = Contexto(null);
        Assert.Equal(0, await sinEmpresa.TextosDelPdf.CountAsync());
        Assert.Equal(1, await sinEmpresa.Database.SqlQueryRaw<int>("""
            SELECT count(*)::int AS "Value" FROM pg_class
            WHERE oid = 'facturacion.textos_del_pdf'::regclass AND relrowsecurity AND relforcerowsecurity
            """).SingleAsync());
    }

    [Fact]
    public async Task La_base_rechaza_mostrar_un_texto_vacio()
    {
        await Agregar(empresaA, Textos());
        await using var db = Contexto(empresaA);

        var error = await Assert.ThrowsAsync<PostgresException>(() =>
            db.Database.ExecuteSqlAsync($"UPDATE facturacion.textos_del_pdf SET fijo_texto = NULL"));

        Assert.Equal("ck_textos_del_pdf_completos", error.ConstraintName);
    }
}
