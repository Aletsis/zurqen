using Microsoft.EntityFrameworkCore;
using Npgsql;
using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Contratos.Folios;
using Zurqen.Nucleo.Infraestructura.Datos;
using Zurqen.Nucleo.Infraestructura.Series;
using Zurqen.Nucleo.Tests.Soporte;

namespace Zurqen.Nucleo.Tests.Integracion;

/// <summary>
/// RF-NUC-09: folios consecutivos por serie, sin huecos ni duplicados, aun con varias personas emitiendo a la vez. Contra
/// PostgreSQL real; "el documento" es una fila que guarda otro contexto en la misma transacción, como hará Facturación.
/// </summary>
public sealed class FoliadorEfTests
{
    private static async Task<(Guid EmpresaId, Guid SerieId, Guid MatrizId)> EmpresaConSerie()
    {
        var empresaId = await BaseDePruebas.CrearEmpresa();
        await using var db = BaseDePruebas.Contexto(empresaId);
        var matriz = await BaseDePruebas.Matriz(db);
        var serie = Crear.Serie("F", TipoDocumento.Factura, matriz, predeterminada: true);
        db.Series.Add(serie);
        await db.SaveChangesAsync();
        return (empresaId, serie.Id, matriz.Id);
    }

    private static Task<Resultado<FolioTomado>> Tomar(
        NucleoDbContext db, Guid serieId, TipoDocumento tipo = TipoDocumento.Factura) =>
        new FoliadorEf(db).TomarSiguienteAsync(serieId, tipo, default);

    /// <summary>Emite un documento completo en su propia petición.</summary>
    private static async Task<long> Emitir(Guid empresaId, Guid serieId, string documento)
    {
        await using var peticion = new PeticionDePrueba(empresaId);
        var tomado = (await Tomar(peticion.Nucleo, serieId)).Valor;
        peticion.Otro.Sucursales.Add(Crear.Sucursal(documento));
        Assert.True((await peticion.UnidadDeTrabajo.GuardarCambiosAsync(default)).EsExito);
        return tomado.Folio;
    }

    private static async Task<long> SiguienteFolio(Guid empresaId, Guid serieId)
    {
        await using var db = BaseDePruebas.Contexto(empresaId);
        return await db.Series.Where(s => s.Id == serieId).Select(s => s.SiguienteFolio).SingleAsync();
    }

    [Fact]
    public async Task Regresa_la_serie_su_sucursal_y_folios_consecutivos()
    {
        var (empresaId, serieId, matrizId) = await EmpresaConSerie();
        await using var peticion = new PeticionDePrueba(empresaId);

        Assert.Equal(new FolioTomado(serieId, matrizId, "F", 1), (await Tomar(peticion.Nucleo, serieId)).Valor);
        Assert.Equal(2, (await Tomar(peticion.Nucleo, serieId)).Valor.Folio);
        Assert.True((await peticion.UnidadDeTrabajo.GuardarCambiosAsync(default)).EsExito);

        Assert.Equal(3, await SiguienteFolio(empresaId, serieId));
    }

    [Fact]
    public async Task Cincuenta_tomas_simultaneas_dan_los_folios_1_a_50_sin_huecos_ni_duplicados()
    {
        var (empresaId, serieId, _) = await EmpresaConSerie();

        var folios = await Task.WhenAll(Enumerable.Range(1, 50).Select(i => Emitir(empresaId, serieId, $"D{i}")));

        Assert.Equal(Enumerable.Range(1, 50).Select(i => (long)i), folios.Order());
        Assert.Equal(51, await SiguienteFolio(empresaId, serieId));
    }

    [Fact]
    public async Task Un_documento_que_no_se_guarda_no_consume_el_folio()
    {
        var (empresaId, serieId, _) = await EmpresaConSerie();

        // La petición termina sin guardar.
        await using (var abandonada = new PeticionDePrueba(empresaId))
        {
            Assert.Equal(1, (await Tomar(abandonada.Nucleo, serieId)).Valor.Folio);
        }

        // El documento choca al guardarse.
        await using (var rechazada = new PeticionDePrueba(empresaId))
        {
            Assert.Equal(1, (await Tomar(rechazada.Nucleo, serieId)).Valor.Folio);
            rechazada.Otro.Sucursales.Add(Crear.Sucursal("MATRIZ"));
            Assert.IsType<ErrorDeConflicto>((await rechazada.UnidadDeTrabajo.GuardarCambiosAsync(default)).Error);
        }

        Assert.Equal(1, await Emitir(empresaId, serieId, "D1"));
        Assert.Equal(2, await SiguienteFolio(empresaId, serieId));
    }

    [Fact]
    public async Task Tambien_toma_el_folio_si_otro_modulo_abrio_la_transaccion()
    {
        var (empresaId, serieId, _) = await EmpresaConSerie();
        await using (var peticion = new PeticionDePrueba(empresaId))
        {
            await peticion.Otro.Database.BeginTransactionAsync();
            Assert.Equal(1, (await Tomar(peticion.Nucleo, serieId)).Valor.Folio);
            await peticion.Otro.Database.RollbackTransactionAsync();
        }

        Assert.Equal(1, await SiguienteFolio(empresaId, serieId));
    }

    [Fact]
    public async Task El_prefijo_no_se_cambia_mientras_alguien_toma_el_primer_folio()
    {
        var (empresaId, serieId, _) = await EmpresaConSerie();
        await using var emision = new PeticionDePrueba(empresaId);
        await Tomar(emision.Nucleo, serieId);

        await using var edicion = BaseDePruebas.Contexto(empresaId);
        var espera = new SeriesRepositorioEf(edicion).ObtenerParaCambiarAsync(serieId, default);
        await Task.Delay(300);
        Assert.False(espera.IsCompleted);
        Assert.True((await emision.UnidadDeTrabajo.GuardarCambiosAsync(default)).EsExito);

        var serie = (await espera.WaitAsync(TimeSpan.FromSeconds(10)))!;
        Assert.IsType<ErrorDeRegla>(serie.CambiarPrefijo(Crear.Prefijo("Z")).Error);
    }

    [Fact]
    public async Task Una_serie_que_no_existe_o_es_de_otra_empresa_no_da_folios()
    {
        var (empresaId, _, _) = await EmpresaConSerie();
        var (otraId, ajena, _) = await EmpresaConSerie();
        await using var db = BaseDePruebas.Contexto(empresaId);

        Assert.Equal(new ErrorNoEncontrado("La serie no existe."), (await Tomar(db, Guid.CreateVersion7())).Error);
        Assert.Equal(new ErrorNoEncontrado("La serie no existe."), (await Tomar(db, ajena)).Error);
        Assert.Equal(1, await SiguienteFolio(otraId, ajena));
    }

    [Fact]
    public async Task Cada_serie_solo_numera_su_tipo_de_documento()
    {
        var (empresaId, serieId, _) = await EmpresaConSerie();
        await using var db = BaseDePruebas.Contexto(empresaId);

        Assert.Equal(
            new ErrorDeRegla("La serie F es de facturas, no de pagos."),
            (await Tomar(db, serieId, TipoDocumento.Pago)).Error);
    }

    [Fact]
    public async Task Una_serie_o_una_sucursal_desactivada_no_da_folios()
    {
        var (empresaId, serieId, matrizId) = await EmpresaConSerie();
        await using (var db = BaseDePruebas.Contexto(empresaId))
        {
            await db.Sucursales.Where(s => s.Id == matrizId).ExecuteUpdateAsync(c => c.SetProperty(s => s.Activa, false));
            Assert.Equal(
                new ErrorDeConflicto("La sucursal Matriz está desactivada y no puede tomar folios."),
                (await Tomar(db, serieId)).Error);
        }

        await using (var db = BaseDePruebas.Contexto(empresaId))
        {
            await db.Series.Where(s => s.Id == serieId).ExecuteUpdateAsync(
                c => c.SetProperty(s => s.Activa, false).SetProperty(s => s.Predeterminada, false));
            Assert.Equal(
                new ErrorDeConflicto("La serie F está desactivada y no puede tomar folios."),
                (await Tomar(db, serieId)).Error);
        }

        Assert.Equal(1, await SiguienteFolio(empresaId, serieId));
    }

    [Fact]
    public async Task La_base_no_admite_un_folio_menor_que_uno()
    {
        var (empresaId, serieId, _) = await EmpresaConSerie();
        await using var db = BaseDePruebas.Contexto(empresaId);

        var ex = await Assert.ThrowsAsync<PostgresException>(() => db.Series
            .Where(s => s.Id == serieId)
            .ExecuteUpdateAsync(c => c.SetProperty(s => s.SiguienteFolio, 0)));

        Assert.Equal("ck_series_siguiente_folio", ex.ConstraintName);
    }
}
