using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio;

namespace Zurqen.Nucleo.Aplicacion.Series;

/// <summary>Series de la empresa activa, activas o no, en orden de alta; de una sucursal si se indica (RF-NUC-09).</summary>
public sealed record ListarSeries(Guid? SucursalId, string? Cursor, int? Limite);

public sealed class ListarSeriesManejador(ISeriesRepositorio series)
    : IManejador<ListarSeries, Pagina<SerieDto>>
{
    public async Task<Resultado<Pagina<SerieDto>>> ManejarAsync(ListarSeries consulta, CancellationToken ct)
    {
        var solicitud = SolicitudDePagina.Crear(consulta.Cursor, consulta.Limite);
        if (solicitud.Error is { } error)
        {
            return error;
        }

        var leidas = await series.ListarAsync(consulta.SucursalId, solicitud.Valor, ct);
        return Pagina.Crear(leidas, solicitud.Valor, SerieDto.Desde);
    }
}
