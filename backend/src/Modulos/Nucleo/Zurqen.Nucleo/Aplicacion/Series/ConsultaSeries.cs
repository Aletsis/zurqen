using Zurqen.Nucleo.Contratos.Folios;
using Zurqen.Nucleo.Dominio.Series;

namespace Zurqen.Nucleo.Aplicacion.Series;

/// <summary>Lo que los demás módulos consultan de las series.</summary>
public sealed class ConsultaSeries(ISeriesRepositorio series) : IConsultaSeries
{
    public async Task<SerieDeEmpresa?> ObtenerAsync(Guid id, CancellationToken ct) =>
        await series.ObtenerAsync(id, ct) is { } s ? De(s) : null;

    public async Task<IReadOnlyList<SerieDeEmpresa>> ListarActivasAsync(TipoDocumento tipoDocumento, CancellationToken ct) =>
        [.. (await series.ListarActivasAsync(tipoDocumento, ct)).Select(De)];

    private static SerieDeEmpresa De(Serie s) =>
        new(s.Id, s.SucursalId, s.TipoDocumento, s.Prefijo.Valor, s.Activa, s.Predeterminada);
}
