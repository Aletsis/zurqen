using Zurqen.Nucleo.Aplicacion.Comun;
using Zurqen.Nucleo.Dominio.Comun;

namespace Zurqen.Nucleo.Aplicacion.Series;

public sealed record ListarSeries(string? Cursor, int? Limite);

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

        var leidas = await series.ListarAsync(solicitud.Valor, ct);
        return Pagina.Crear(leidas, solicitud.Valor, SerieDto.Desde);
    }
}
