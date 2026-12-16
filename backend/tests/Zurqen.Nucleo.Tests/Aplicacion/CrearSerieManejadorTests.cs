using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Aplicacion.Series;
using Zurqen.Nucleo.Dominio.Series;
using Zurqen.Nucleo.Tests.Soporte;

namespace Zurqen.Nucleo.Tests.Aplicacion;

public sealed class CrearSerieManejadorTests
{
    private readonly SeriesEnMemoria series = new();
    private readonly BitacoraEnMemoria bitacora = new();

    [Fact]
    public async Task Crea_la_serie_con_el_prefijo_normalizado()
    {
        var unidad = new UnidadDeTrabajoFalsa();

        var resultado = await new CrearSerieManejador(series, bitacora, unidad)
            .ManejarAsync(new CrearSerie(TipoDocumento.Factura, " a "), default);

        Assert.Equal("A", resultado.Valor.Prefijo);
        Assert.Equal(1, resultado.Valor.SiguienteFolio);
        var serie = Assert.Single(series.Guardadas);
        Assert.Equal(1, unidad.Guardados);
        Assert.Equal(
            [new RegistroPedido("serie.creada", "serie", serie.Id, null,
                $$"""{"id":"{{serie.Id}}","tipoDocumento":"Factura","prefijo":"A","siguienteFolio":1}""", null)],
            bitacora.Registros);
    }

    [Fact]
    public async Task Prefijo_invalido_no_guarda_nada()
    {
        var unidad = new UnidadDeTrabajoFalsa();

        var resultado = await new CrearSerieManejador(series, bitacora, unidad)
            .ManejarAsync(new CrearSerie(TipoDocumento.Pago, "  "), default);

        Assert.IsType<ErrorDeValidacion>(resultado.Error);
        Assert.Empty(series.Guardadas);
        Assert.Empty(bitacora.Registros);
        Assert.Equal(0, unidad.Guardados);
    }

    [Fact]
    public async Task Tipo_de_documento_inexistente_no_guarda_nada()
    {
        var unidad = new UnidadDeTrabajoFalsa();

        var resultado = await new CrearSerieManejador(series, bitacora, unidad)
            .ManejarAsync(new CrearSerie((TipoDocumento)99, "A"), default);

        var error = Assert.IsType<ErrorDeValidacion>(resultado.Error);
        Assert.Contains("tipoDocumento", error.Errores.Keys);
        Assert.Empty(series.Guardadas);
        Assert.Equal(0, unidad.Guardados);
    }

    [Fact]
    public async Task Otro_error_al_guardar_se_propaga_sin_cambios()
    {
        var falla = new ErrorDeRegla("La base rechazó el cambio.");

        var resultado = await new CrearSerieManejador(series, bitacora, new UnidadDeTrabajoFalsa(falla))
            .ManejarAsync(new CrearSerie(TipoDocumento.Factura, "A"), default);

        Assert.Same(falla, resultado.Error);
    }

    [Fact]
    public async Task Serie_existente_es_conflicto()
    {
        series.Agregar(Crear.Serie("COT", TipoDocumento.Cotizacion));

        var resultado = await new CrearSerieManejador(series, bitacora, new UnidadDeTrabajoFalsa())
            .ManejarAsync(new CrearSerie(TipoDocumento.Cotizacion, "cot"), default);

        var error = Assert.IsType<ErrorDeConflicto>(resultado.Error);
        Assert.Equal("Ya existe la serie COT para Cotizacion.", error.Mensaje);
        Assert.Empty(bitacora.Registros);
    }

    [Fact]
    public async Task Duplicado_detectado_por_la_base_tambien_es_conflicto_con_mensaje_claro()
    {
        var unidad = new UnidadDeTrabajoFalsa(new ErrorDeConflicto("El registro ya existe."));

        var resultado = await new CrearSerieManejador(series, bitacora, unidad)
            .ManejarAsync(new CrearSerie(TipoDocumento.Factura, "A"), default);

        var error = Assert.IsType<ErrorDeConflicto>(resultado.Error);
        Assert.Equal("Ya existe la serie A para Factura.", error.Mensaje);
    }
}
