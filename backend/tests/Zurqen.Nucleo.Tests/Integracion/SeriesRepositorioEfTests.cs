using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio;
using Zurqen.Compartido.Infraestructura;
using Zurqen.Nucleo.Dominio.Series;
using Zurqen.Nucleo.Infraestructura.Datos;
using Zurqen.Nucleo.Infraestructura.Series;
using Zurqen.Nucleo.Tests.Soporte;

namespace Zurqen.Nucleo.Tests.Integracion;

public sealed class SeriesRepositorioEfTests
{
    [Fact]
    public async Task Pagina_por_cursor_sin_repetir_ni_saltar()
    {
        var empresaId = await BaseDePruebas.CrearEmpresa();
        await using (var db = BaseDePruebas.Contexto(empresaId))
        {
            db.Series.AddRange(Crear.Serie("A"), Crear.Serie("B"), Crear.Serie("C"));
            await db.SaveChangesAsync();
        }

        await using var lectura = BaseDePruebas.Contexto(empresaId);
        var repositorio = new SeriesRepositorioEf(lectura);
        var vistos = new List<string>();
        string? cursor = null;
        do
        {
            var solicitud = SolicitudDePagina.Crear(cursor, 2).Valor;
            var pagina = Pagina.Crear(await repositorio.ListarAsync(solicitud, default), solicitud, s => s.Prefijo.Valor);
            vistos.AddRange(pagina.Elementos);
            cursor = pagina.SiguienteCursor;
        }
        while (cursor is not null);

        // UUID v7 ordena por milisegundo; dentro del mismo milisegundo el orden es arbitrario pero estable.
        Assert.Equal(["A", "B", "C"], vistos.Order());
    }

    [Fact]
    public async Task Existe_compara_por_tipo_y_prefijo()
    {
        var empresaId = await BaseDePruebas.CrearEmpresa();
        await using var db = BaseDePruebas.Contexto(empresaId);
        db.Series.Add(Crear.Serie("COT", TipoDocumento.Cotizacion));
        await db.SaveChangesAsync();
        var repositorio = new SeriesRepositorioEf(db);

        Assert.True(await repositorio.ExisteAsync(TipoDocumento.Cotizacion, Crear.Prefijo("cot"), default));
        Assert.False(await repositorio.ExisteAsync(TipoDocumento.Factura, Crear.Prefijo("COT"), default));
    }

    [Fact]
    public async Task Guardar_un_duplicado_regresa_conflicto_en_lugar_de_excepcion()
    {
        var empresaId = await BaseDePruebas.CrearEmpresa();
        await using var db = BaseDePruebas.Contexto(empresaId);
        db.Series.AddRange(Crear.Serie("DUP"), Crear.Serie("DUP"));

        var resultado = await new UnidadDeTrabajoEf(db.Transaccion).GuardarCambiosAsync(default);

        var error = Assert.IsType<ErrorDeConflicto>(resultado.Error);
        Assert.Equal("El registro ya existe.", error.Mensaje);
    }

    [Fact]
    public async Task Obtener_regresa_la_serie_guardada_o_null()
    {
        var empresaId = await BaseDePruebas.CrearEmpresa();
        var serie = Crear.Serie("OBT");
        await using (var db = BaseDePruebas.Contexto(empresaId))
        {
            db.Series.Add(serie);
            await db.SaveChangesAsync();
        }

        await using var lectura = BaseDePruebas.Contexto(empresaId);
        var repositorio = new SeriesRepositorioEf(lectura);

        Assert.Equal("OBT", (await repositorio.ObtenerAsync(serie.Id, default))!.Prefijo.Valor);
        Assert.Null(await repositorio.ObtenerAsync(Guid.CreateVersion7(), default));
    }
}
