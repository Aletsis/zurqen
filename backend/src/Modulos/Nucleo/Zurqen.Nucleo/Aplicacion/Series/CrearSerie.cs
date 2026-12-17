using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Contratos.Bitacora;
using Zurqen.Nucleo.Dominio.Bitacora;
using Zurqen.Nucleo.Dominio.Series;

namespace Zurqen.Nucleo.Aplicacion.Series;

public sealed record CrearSerie(TipoDocumento TipoDocumento, string Prefijo);

public sealed class CrearSerieManejador(ISeriesRepositorio series, IBitacora bitacora, IUnidadDeTrabajo unidadDeTrabajo)
    : IManejador<CrearSerie, SerieDto>
{
    public async Task<Resultado<SerieDto>> ManejarAsync(CrearSerie comando, CancellationToken ct)
    {
        var prefijo = Prefijo.Crear(comando.Prefijo);
        if (prefijo.Error is { } errorDePrefijo)
        {
            return errorDePrefijo;
        }

        var serie = Serie.Crear(comando.TipoDocumento, prefijo.Valor);
        if (serie.Error is { } errorDeSerie)
        {
            return errorDeSerie;
        }

        if (await series.ExisteAsync(comando.TipoDocumento, prefijo.Valor, ct))
        {
            return Duplicada(comando.TipoDocumento, prefijo.Valor);
        }

        series.Agregar(serie.Valor);
        bitacora.Registrar(
            AccionesDelNucleo.SerieCreada, AccionesDelNucleo.EntidadSerie, serie.Valor.Id, null, SerieDto.Desde(serie.Valor));
        var guardado = await unidadDeTrabajo.GuardarCambiosAsync(ct);

        // Si otra petición creó la misma serie entre la revisión y el guardado, la base la rechaza.
        return guardado.Error switch
        {
            null => SerieDto.Desde(serie.Valor),
            ErrorDeConflicto => Duplicada(comando.TipoDocumento, prefijo.Valor),
            var otro => otro,
        };
    }

    private static ErrorDeConflicto Duplicada(TipoDocumento tipo, Prefijo prefijo) =>
        new($"Ya existe la serie {prefijo} para {tipo}.");
}
