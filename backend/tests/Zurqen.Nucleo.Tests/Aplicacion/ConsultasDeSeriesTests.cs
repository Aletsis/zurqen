using Zurqen.Nucleo.Aplicacion.Series;
using Zurqen.Nucleo.Dominio.Comun;
using Zurqen.Nucleo.Tests.Soporte;

namespace Zurqen.Nucleo.Tests.Aplicacion;

public sealed class ConsultasDeSeriesTests
{
    private readonly SeriesEnMemoria series = new();

    [Fact]
    public async Task Obtener_una_serie_inexistente_es_no_encontrado()
    {
        var resultado = await new ObtenerSerieManejador(series).ManejarAsync(new ObtenerSerie(Guid.NewGuid()), default);

        Assert.IsType<ErrorNoEncontrado>(resultado.Error);
    }

    [Fact]
    public async Task Listar_entrega_paginas_hasta_agotar_las_series()
    {
        series.Agregar(Crear.Serie("A"));
        series.Agregar(Crear.Serie("B"));
        series.Agregar(Crear.Serie("C"));
        var manejador = new ListarSeriesManejador(series);

        var primera = (await manejador.ManejarAsync(new ListarSeries(null, 2), default)).Valor;
        var segunda = (await manejador.ManejarAsync(new ListarSeries(primera.SiguienteCursor, 2), default)).Valor;

        Assert.Equal(2, primera.Elementos.Count);
        Assert.NotNull(primera.SiguienteCursor);
        Assert.Single(segunda.Elementos);
        Assert.Null(segunda.SiguienteCursor);
        Assert.Equal(3, primera.Elementos.Concat(segunda.Elementos).Select(s => s.Id).Distinct().Count());
    }

    [Theory]
    [InlineData("no-es-cursor", 10, "cursor")]
    [InlineData(null, 0, "limite")]
    [InlineData(null, 201, "limite")]
    public async Task Listar_rechaza_cursor_o_limite_invalidos(string? cursor, int limite, string campo)
    {
        var resultado = await new ListarSeriesManejador(series).ManejarAsync(new ListarSeries(cursor, limite), default);

        var error = Assert.IsType<ErrorDeValidacion>(resultado.Error);
        Assert.Contains(campo, error.Errores.Keys);
    }
}
