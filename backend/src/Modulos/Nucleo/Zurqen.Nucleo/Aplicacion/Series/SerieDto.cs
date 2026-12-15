using Zurqen.Nucleo.Dominio.Series;

namespace Zurqen.Nucleo.Aplicacion.Series;

public sealed record SerieDto(Guid Id, TipoDocumento TipoDocumento, string Prefijo, long SiguienteFolio)
{
    public static SerieDto Desde(Serie serie) =>
        new(serie.Id, serie.TipoDocumento, serie.Prefijo.Valor, serie.SiguienteFolio);
}
