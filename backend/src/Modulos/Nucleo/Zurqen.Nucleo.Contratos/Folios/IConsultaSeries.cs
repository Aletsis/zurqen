namespace Zurqen.Nucleo.Contratos.Folios;

/// <summary>Una serie de folios de la empresa activa, como la ven los demás módulos.</summary>
/// <param name="Predeterminada">La que se propone para su tipo de documento en su sucursal.</param>
public sealed record SerieDeEmpresa(
    Guid Id, Guid SucursalId, TipoDocumento TipoDocumento, string Prefijo, bool Activa, bool Predeterminada);

/// <summary>Series de la empresa activa para los demás módulos (RF-NUC-09). Los folios se toman con <see cref="IFoliador"/>.</summary>
public interface IConsultaSeries
{
    /// <summary>La serie, activa o no, o null si no existe en la empresa activa.</summary>
    Task<SerieDeEmpresa?> ObtenerAsync(Guid id, CancellationToken ct);

    /// <summary>Las activas de ese tipo en todas las sucursales, en orden de alta.</summary>
    Task<IReadOnlyList<SerieDeEmpresa>> ListarActivasAsync(TipoDocumento tipoDocumento, CancellationToken ct);
}
