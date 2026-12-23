using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Aplicacion.Series;
using Zurqen.Nucleo.Contratos.Folios;
using Zurqen.Nucleo.Tests.Soporte;

namespace Zurqen.Nucleo.Tests.Aplicacion;

public sealed class ConsultasDeSeriesTests
{
    private readonly SeriesEnMemoria series = new();

    [Fact]
    public async Task Obtener_una_serie_inexistente_es_no_encontrado()
    {
        var resultado = await new ObtenerSerieManejador(series).ManejarAsync(new ObtenerSerie(Guid.NewGuid()), default);

        var error = Assert.IsType<ErrorNoEncontrado>(resultado.Error);
        Assert.Equal("La serie no existe.", error.Mensaje);
    }

    [Fact]
    public async Task Obtener_una_serie_existente_regresa_sus_datos()
    {
        var serie = Crear.Serie("NC", TipoDocumento.NotaCredito);
        series.Agregar(serie);

        var dto = (await new ObtenerSerieManejador(series).ManejarAsync(new ObtenerSerie(serie.Id), default)).Valor;

        Assert.Equal(new SerieDto(serie.Id, serie.SucursalId, TipoDocumento.NotaCredito, "NC", 1, true, false), dto);
    }

    [Fact]
    public async Task Listar_entrega_paginas_hasta_agotar_las_series()
    {
        series.Agregar(Crear.Serie("A"));
        series.Agregar(Crear.Serie("B"));
        series.Agregar(Crear.Serie("C"));
        var manejador = new ListarSeriesManejador(series);

        var primera = (await manejador.ManejarAsync(new ListarSeries(null, null, 2), default)).Valor;
        var segunda = (await manejador.ManejarAsync(new ListarSeries(null, primera.SiguienteCursor, 2), default)).Valor;

        Assert.Equal(2, primera.Elementos.Count);
        Assert.NotNull(primera.SiguienteCursor);
        Assert.Single(segunda.Elementos);
        Assert.Null(segunda.SiguienteCursor);
        Assert.Equal(3, primera.Elementos.Concat(segunda.Elementos).Select(s => s.Id).Distinct().Count());
    }

    [Fact]
    public async Task Listar_puede_quedarse_con_las_de_una_sucursal()
    {
        var serie = Crear.Serie("A");
        series.Agregar(serie);
        series.Agregar(Crear.Serie("B"));

        var pagina = (await new ListarSeriesManejador(series)
            .ManejarAsync(new ListarSeries(serie.SucursalId, null, null), default)).Valor;

        Assert.Equal([serie.Id], pagina.Elementos.Select(s => s.Id));
    }

    [Theory]
    [InlineData("no-es-cursor", 10, "cursor")]
    [InlineData(null, 0, "limite")]
    [InlineData(null, 201, "limite")]
    public async Task Listar_rechaza_cursor_o_limite_invalidos(string? cursor, int limite, string campo)
    {
        var resultado = await new ListarSeriesManejador(series).ManejarAsync(new ListarSeries(null, cursor, limite), default);

        var error = Assert.IsType<ErrorDeValidacion>(resultado.Error);
        Assert.Contains(campo, error.Errores.Keys);
    }

    [Fact]
    public async Task Los_demas_modulos_leen_una_serie_y_las_activas_de_un_tipo()
    {
        var factura = Crear.Serie("F", TipoDocumento.Factura, predeterminada: true);
        var cerrada = Crear.Serie("G", TipoDocumento.Factura);
        cerrada.Desactivar(hayOtraActiva: true);
        series.Agregar(factura);
        series.Agregar(cerrada);
        series.Agregar(Crear.Serie("C"));
        var consulta = new ConsultaSeries(series);

        var esperada = new SerieDeEmpresa(factura.Id, factura.SucursalId, TipoDocumento.Factura, "F", true, true);
        Assert.Equal([esperada], await consulta.ListarActivasAsync(TipoDocumento.Factura, default));
        Assert.Equal(esperada, await consulta.ObtenerAsync(factura.Id, default));
        Assert.False((await consulta.ObtenerAsync(cerrada.Id, default))!.Activa);
        Assert.Null(await consulta.ObtenerAsync(Guid.CreateVersion7(), default));
    }
}
