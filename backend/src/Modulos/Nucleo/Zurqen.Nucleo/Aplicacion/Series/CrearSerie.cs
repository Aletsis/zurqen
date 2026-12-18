using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Aplicacion.Sucursales;
using Zurqen.Nucleo.Contratos.Bitacora;
using Zurqen.Nucleo.Contratos.Folios;
using Zurqen.Nucleo.Dominio.Bitacora;
using Zurqen.Nucleo.Dominio.Series;

namespace Zurqen.Nucleo.Aplicacion.Series;

/// <summary>Alta de una serie en una sucursal de la empresa activa (RF-NUC-09).</summary>
public sealed record CrearSerie(Guid SucursalId, TipoDocumento TipoDocumento, string? Prefijo);

/// <summary>La primera serie activa de un tipo en la sucursal queda como predeterminada.</summary>
public sealed class CrearSerieManejador(
    ISeriesRepositorio series, ISucursalesRepositorio sucursales, IBitacora bitacora, IUnidadDeTrabajo unidadDeTrabajo)
    : IManejador<CrearSerie, SerieDto>
{
    public async Task<Resultado<SerieDto>> ManejarAsync(CrearSerie comando, CancellationToken ct)
    {
        var prefijo = Prefijo.Crear(comando.Prefijo);
        await series.BloquearCambiosAsync(ct);
        var sucursal = await sucursales.ObtenerAsync(comando.SucursalId, ct);
        var sinSucursal = sucursal is null
            ? ErrorDeValidacion.EnCampo("sucursalId", "Elige una sucursal de la empresa.")
            : null;
        if (ErrorDeValidacion.Unir(sinSucursal, prefijo.Error) is { } invalidos)
        {
            return invalidos;
        }

        var predeterminada = await series.ObtenerPredeterminadaAsync(comando.SucursalId, comando.TipoDocumento, ct);
        var serie = Serie.Crear(sucursal!, comando.TipoDocumento, prefijo.Valor, predeterminada is not null);
        if (serie.Error is { } rechazo)
        {
            return rechazo;
        }

        var nueva = serie.Valor;
        if (await series.ExisteAsync(nueva.TipoDocumento, nueva.Prefijo, null, ct))
        {
            return ErroresDeSeries.Duplicada(nueva.TipoDocumento, nueva.Prefijo);
        }

        series.Agregar(nueva);
        bitacora.Registrar(
            AccionesDelNucleo.SerieCreada,
            AccionesDelNucleo.EntidadSerie,
            nueva.Id,
            null,
            SerieEnBitacora.De(nueva, sucursal!));
        var guardado = await unidadDeTrabajo.GuardarCambiosAsync(ct);
        return guardado.Error is { } error ? error : SerieDto.Desde(nueva);
    }
}
