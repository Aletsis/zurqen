using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Aplicacion.Sucursales;
using Zurqen.Nucleo.Contratos.Bitacora;
using Zurqen.Nucleo.Dominio.Bitacora;

namespace Zurqen.Nucleo.Aplicacion.Series;

/// <summary>Activa o desactiva una serie de la empresa activa (RF-NUC-09).</summary>
public sealed record CambiarEstadoDeSerie(Guid Id, bool Activa);

/// <summary>
/// Una serie desactivada conserva sus folios y sigue donde se quedó si se vuelve a activar. Pedir el estado que ya tiene no
/// cambia nada ni va a la bitácora.
/// </summary>
public sealed class CambiarEstadoDeSerieManejador(
    ISeriesRepositorio series, ISucursalesRepositorio sucursales, IBitacora bitacora, IUnidadDeTrabajo unidadDeTrabajo)
    : IManejador<CambiarEstadoDeSerie, SerieDto>
{
    public async Task<Resultado<SerieDto>> ManejarAsync(CambiarEstadoDeSerie comando, CancellationToken ct)
    {
        await series.BloquearCambiosAsync(ct);
        if (await series.ObtenerParaCambiarAsync(comando.Id, ct) is not { } serie)
        {
            return ErroresDeSeries.NoExiste();
        }

        if (serie.Activa == comando.Activa)
        {
            return SerieDto.Desde(serie);
        }

        var sucursal = (await sucursales.ObtenerAsync(serie.SucursalId, ct))!;
        var antes = SerieEnBitacora.De(serie, sucursal);
        if (comando.Activa)
        {
            var predeterminada = await series.ObtenerPredeterminadaAsync(serie.SucursalId, serie.TipoDocumento, ct);
            serie.Activar(predeterminada is not null);
        }
        else if (serie.Desactivar(await series.HayOtraActivaAsync(serie, ct)).Error is { } esLaPredeterminada)
        {
            return esLaPredeterminada;
        }

        bitacora.Registrar(
            comando.Activa ? AccionesDelNucleo.SerieActivada : AccionesDelNucleo.SerieDesactivada,
            AccionesDelNucleo.EntidadSerie,
            serie.Id,
            antes,
            SerieEnBitacora.De(serie, sucursal));
        var guardado = await unidadDeTrabajo.GuardarCambiosAsync(ct);
        return guardado.Error is { } error ? error : SerieDto.Desde(serie);
    }
}
