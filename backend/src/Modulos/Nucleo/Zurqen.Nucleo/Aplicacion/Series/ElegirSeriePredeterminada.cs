using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Aplicacion.Sucursales;
using Zurqen.Nucleo.Contratos.Bitacora;
using Zurqen.Nucleo.Dominio.Bitacora;

namespace Zurqen.Nucleo.Aplicacion.Series;

/// <summary>La serie que se propone para su tipo de documento en su sucursal (RF-NUC-09); la anterior deja de serlo.</summary>
public sealed record ElegirSeriePredeterminada(Guid Id);

/// <summary>La bitácora lleva la serie que lo era y la que quedó. Si ya lo era, no guarda ni registra.</summary>
public sealed class ElegirSeriePredeterminadaManejador(
    ISeriesRepositorio series, ISucursalesRepositorio sucursales, IBitacora bitacora, IUnidadDeTrabajo unidadDeTrabajo)
    : IManejador<ElegirSeriePredeterminada, SerieDto>
{
    public async Task<Resultado<SerieDto>> ManejarAsync(ElegirSeriePredeterminada comando, CancellationToken ct)
    {
        await series.BloquearCambiosAsync(ct);
        if (await series.ObtenerParaCambiarAsync(comando.Id, ct) is not { } serie)
        {
            return ErroresDeSeries.NoExiste();
        }

        if (serie.Predeterminada)
        {
            return SerieDto.Desde(serie);
        }

        var anterior = await series.ObtenerPredeterminadaAsync(serie.SucursalId, serie.TipoDocumento, ct);
        if (serie.HacerPredeterminada().Error is { } desactivada)
        {
            return desactivada;
        }

        var sucursal = (await sucursales.ObtenerAsync(serie.SucursalId, ct))!;
        // Como está activa y no lo era, siempre hay una anterior.
        await series.QuitarPredeterminadaAsync(anterior!.Id, ct);
        bitacora.Registrar(
            AccionesDelNucleo.SeriePredeterminadaElegida,
            AccionesDelNucleo.EntidadSerie,
            serie.Id,
            SerieEnBitacora.De(anterior, sucursal),
            SerieEnBitacora.De(serie, sucursal));
        var guardado = await unidadDeTrabajo.GuardarCambiosAsync(ct);
        return guardado.Error is { } error ? error : SerieDto.Desde(serie);
    }
}
