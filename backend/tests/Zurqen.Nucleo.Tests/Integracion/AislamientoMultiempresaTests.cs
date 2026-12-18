using Microsoft.EntityFrameworkCore;
using Npgsql;
using Zurqen.Nucleo.Contratos.Folios;
using Zurqen.Nucleo.Dominio.Series;
using Zurqen.Nucleo.Tests.Soporte;

namespace Zurqen.Nucleo.Tests.Integracion;

/// <summary>
/// RF-NUC-04 / RNF-SEG-02: dos empresas operan sin ver datos entre sí.
/// Corre contra PostgreSQL real con el rol de la app, sobre la base zurqen_test migrada.
/// </summary>
public sealed class AislamientoMultiempresaTests
{
    private static async Task<(Guid EmpresaId, Guid SerieId)> CrearEmpresaConSerie(string prefijo)
    {
        var empresaId = await BaseDePruebas.CrearEmpresa();
        await using var db = BaseDePruebas.Contexto(empresaId);
        var serie = Crear.Serie(prefijo, sucursal: await BaseDePruebas.Matriz(db));
        db.Series.Add(serie);
        await db.SaveChangesAsync();
        return (empresaId, serie.Id);
    }

    [Fact]
    public async Task Cada_empresa_ve_solo_sus_propios_datos()
    {
        var a = await CrearEmpresaConSerie("A");
        var b = await CrearEmpresaConSerie("B");

        await using var db = BaseDePruebas.Contexto(a.EmpresaId);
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

        await using var db = BaseDePruebas.Contexto(null);

        Assert.Equal(0, await db.Empresas.CountAsync());
        Assert.Equal(0, await db.Series.CountAsync());
    }

    [Fact]
    public async Task No_se_puede_insertar_en_otra_empresa()
    {
        var a = await CrearEmpresaConSerie("D");
        var b = await CrearEmpresaConSerie("E");
        var ajena = Crear.Serie("X", TipoDocumento.Factura);
        ajena.AsignarEmpresa(b.EmpresaId);

        await using var db = BaseDePruebas.Contexto(a.EmpresaId);
        db.Series.Add(ajena);

        var ex = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        var pg = Assert.IsType<PostgresException>(ex.InnerException);
        Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, pg.SqlState);
    }

    [Fact]
    public async Task No_se_pueden_modificar_datos_de_otra_empresa_ni_borrar_series()
    {
        var a = await CrearEmpresaConSerie("F");
        var b = await CrearEmpresaConSerie("G");

        await using (var db = BaseDePruebas.Contexto(a.EmpresaId))
        {
            var modificadas = await db.Series.Where(s => s.Id == b.SerieId)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.SiguienteFolio, 999));
            Assert.Equal(0, modificadas);
            foreach (var id in new[] { a.SerieId, b.SerieId })
            {
                var ex = await Assert.ThrowsAsync<PostgresException>(
                    () => db.Series.Where(s => s.Id == id).ExecuteDeleteAsync());
                Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, ex.SqlState);
            }
        }

        await using var dbB = BaseDePruebas.Contexto(b.EmpresaId);
        var serieB = await dbB.Series.SingleAsync(s => s.Id == b.SerieId);
        Assert.Equal(1, serieB.SiguienteFolio);
    }

    [Fact]
    public async Task Las_operaciones_sincronas_tambien_respetan_la_empresa_activa()
    {
        var a = await BaseDePruebas.CrearEmpresa();
        var b = await BaseDePruebas.CrearEmpresa();
        Serie serie;

        using (var db = BaseDePruebas.Contexto(a))
        {
            serie = Crear.Serie("SYNC", sucursal: db.Sucursales.AsNoTracking().Single());
            db.Series.Add(serie);
            db.SaveChanges();
        }

        using var dbA = BaseDePruebas.Contexto(a);
        using var dbB = BaseDePruebas.Contexto(b);
        Assert.Equal(a, dbA.Series.Single(s => s.Id == serie.Id).EmpresaId);
        Assert.False(dbB.Series.Any(s => s.Id == serie.Id));
    }

    [Fact]
    public async Task Guardar_sin_empresa_activa_falla_antes_de_llegar_a_la_base()
    {
        await using var db = BaseDePruebas.Contexto(null);
        db.Series.Add(Crear.Serie("P", TipoDocumento.Pago));

        await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
    }
}
