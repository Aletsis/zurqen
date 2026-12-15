using Zurqen.Nucleo.Aplicacion.Comun;
using Zurqen.Nucleo.Dominio.Comun;

namespace Zurqen.Nucleo.Aplicacion.Series;

public sealed record ObtenerSerie(Guid Id);

public sealed class ObtenerSerieManejador(ISeriesRepositorio series) : IManejador<ObtenerSerie, SerieDto>
{
    public async Task<Resultado<SerieDto>> ManejarAsync(ObtenerSerie consulta, CancellationToken ct) =>
        await series.ObtenerAsync(consulta.Id, ct) is { } serie
            ? SerieDto.Desde(serie)
            : new ErrorNoEncontrado("La serie no existe.");
}
