using Microsoft.EntityFrameworkCore;
using Npgsql;
using Zurqen.Nucleo.Datos;
using Zurqen.Nucleo.Empresas;
using Zurqen.Nucleo.Multiempresa;
using Zurqen.Nucleo.Series;

namespace Zurqen.Nucleo.Tests;

/// <summary>
/// Puerta de la fase 0: dos empresas operan sin ver datos entre sí.
/// Corre contra PostgreSQL real con el rol de la app (sin BYPASSRLS), sobre la base zurqen_test migrada.
/// </summary>
public sealed class AislamientoMultiempresaTests
{
    private static readonly string ConnectionString =
        Environment.GetEnvironmentVariable("ZURQEN_TEST_CS")
        ?? "Host=localhost;Database=zurqen_test;Username=zurqen_app;Password=zurqen_app_dev";

    private static ZurqenDbContext Contexto(Guid? empresaId)
    {
        var empresa = new EmpresaActual();
        if (empresaId is { } id)
        {
            empresa.Establecer(id);
        }

        var builder = new DbContextOptionsBuilder<ZurqenDbContext>();
        builder.UsarZurqen(ConnectionString, empresa);
        return new ZurqenDbContext(builder.Options, empresa);
    }

    /// <summary>Da de alta una empresa con una serie; la empresa se crea dentro de su propio contexto.</summary>
    private static async Task<(Guid EmpresaId, Guid SerieId)> CrearEmpresaConSerie(string prefijo)
    {
        var empresa = new Empresa
        {
            Rfc = RfcAleatorio(),
            RazonSocial = $"EMPRESA {prefijo}",
            RegimenFiscal = "601",
            CodigoPostal = "06600",
        };
        var serie = new Serie { TipoDocumento = TipoDocumento.Cotizacion, Prefijo = prefijo };

        await using var db = Contexto(empresa.Id);
        db.Empresas.Add(empresa);
        await db.SaveChangesAsync();
        db.Series.Add(serie);
        await db.SaveChangesAsync();
        return (empresa.Id, serie.Id);
    }

    private static string RfcAleatorio() =>
        "TST" + Guid.NewGuid().ToString("N")[..9].ToUpperInvariant();

    [Fact]
    public async Task Cada_empresa_ve_solo_sus_propios_datos()
    {
        var a = await CrearEmpresaConSerie("A");
        var b = await CrearEmpresaConSerie("B");

        await using var db = Contexto(a.EmpresaId);
        var empresas = await db.Empresas.Select(e => e.Id).ToListAsync();
        var series = await db.Series.Select(s => s.Id).ToListAsync();

        Assert.Equal([a.EmpresaId], empresas);
        Assert.Equal([a.SerieId], series);
        Assert.DoesNotContain(b.SerieId, series);
    }

    [Fact]
    public async Task Sin_empresa_activa_no_hay_filas()
    {
        await CrearEmpresaConSerie("C");

        await using var db = Contexto(null);

        Assert.Equal(0, await db.Empresas.CountAsync());
        Assert.Equal(0, await db.Series.CountAsync());
    }

    [Fact]
    public async Task No_se_puede_insertar_en_otra_empresa()
    {
        var a = await CrearEmpresaConSerie("D");
        var b = await CrearEmpresaConSerie("E");

        await using var db = Contexto(a.EmpresaId);
        db.Series.Add(new Serie { EmpresaId = b.EmpresaId, TipoDocumento = TipoDocumento.Factura, Prefijo = "X" });

        var ex = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        var pg = Assert.IsType<PostgresException>(ex.InnerException);
        Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, pg.SqlState);
    }

    [Fact]
    public async Task No_se_pueden_modificar_ni_borrar_datos_de_otra_empresa()
    {
        var a = await CrearEmpresaConSerie("F");
        var b = await CrearEmpresaConSerie("G");

        await using (var db = Contexto(a.EmpresaId))
        {
            var modificadas = await db.Series.Where(s => s.Id == b.SerieId)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.SiguienteFolio, 999));
            var borradas = await db.Series.Where(s => s.Id == b.SerieId).ExecuteDeleteAsync();

            Assert.Equal(0, modificadas);
            Assert.Equal(0, borradas);
        }

        await using var dbB = Contexto(b.EmpresaId);
        var serieB = await dbB.Series.SingleAsync(s => s.Id == b.SerieId);
        Assert.Equal(1, serieB.SiguienteFolio);
    }

    [Fact]
    public async Task Guardar_sin_empresa_activa_falla_antes_de_llegar_a_la_base()
    {
        await using var db = Contexto(null);
        db.Series.Add(new Serie { TipoDocumento = TipoDocumento.Pago, Prefijo = "P" });

        await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
    }
}
