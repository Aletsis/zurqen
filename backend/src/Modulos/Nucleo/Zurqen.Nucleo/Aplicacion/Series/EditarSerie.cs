using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Aplicacion.Sucursales;
using Zurqen.Nucleo.Contratos.Bitacora;
using Zurqen.Nucleo.Dominio.Bitacora;
using Zurqen.Nucleo.Dominio.Series;

namespace Zurqen.Nucleo.Aplicacion.Series;

/// <summary>El cuerpo de <c>PUT /series/{id}</c>.</summary>
public sealed record CambiosDeSerie(string? Prefijo);

/// <summary>Cambia el prefijo de una serie que todavía no tiene folios tomados (RF-NUC-09).</summary>
public sealed record EditarSerie(Guid Id, CambiosDeSerie Datos);

/// <summary>Si nada cambia, no guarda ni registra.</summary>
public sealed class EditarSerieManejador(
    ISeriesRepositorio series, ISucursalesRepositorio sucursales, IBitacora bitacora, IUnidadDeTrabajo unidadDeTrabajo)
    : IManejador<EditarSerie, SerieDto>
{
    public async Task<Resultado<SerieDto>> ManejarAsync(EditarSerie comando, CancellationToken ct)
    {
        var prefijo = Prefijo.Crear(comando.Datos.Prefijo);
        if (prefijo.Error is { } invalido)
        {
            return invalido;
        }

        await series.BloquearCambiosAsync(ct);
        if (await series.ObtenerParaCambiarAsync(comando.Id, ct) is not { } serie)
        {
            return ErroresDeSeries.NoExiste();
        }

        var sucursal = (await sucursales.ObtenerAsync(serie.SucursalId, ct))!;
        var antes = SerieEnBitacora.De(serie, sucursal);
        var cambio = serie.CambiarPrefijo(prefijo.Valor);
        if (cambio.Error is { } conFolios)
        {
            return conFolios;
        }

        if (!cambio.Valor)
        {
            return SerieDto.Desde(serie);
        }

        if (await series.ExisteAsync(serie.TipoDocumento, serie.Prefijo, serie.Id, ct))
        {
            return ErroresDeSeries.Duplicada(serie.TipoDocumento, serie.Prefijo);
        }

        bitacora.Registrar(
            AccionesDelNucleo.SerieEditada,
            AccionesDelNucleo.EntidadSerie,
            serie.Id,
            antes,
            SerieEnBitacora.De(serie, sucursal));
        var guardado = await unidadDeTrabajo.GuardarCambiosAsync(ct);
        return guardado.Error is { } error ? error : SerieDto.Desde(serie);
    }
}
