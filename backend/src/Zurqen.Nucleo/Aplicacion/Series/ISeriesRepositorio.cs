using Zurqen.Nucleo.Aplicacion.Comun;
using Zurqen.Nucleo.Dominio.Series;

namespace Zurqen.Nucleo.Aplicacion.Series;

/// <summary>Series de la empresa activa. El filtro por empresa lo aplica RLS, no el repositorio.</summary>
public interface ISeriesRepositorio
{
    Task<Serie?> ObtenerAsync(Guid id, CancellationToken ct);

    Task<bool> ExisteAsync(TipoDocumento tipoDocumento, Prefijo prefijo, CancellationToken ct);

    /// <summary>Lee hasta <see cref="SolicitudDePagina.CantidadALeer"/> series en orden de alta.</summary>
    Task<IReadOnlyList<Serie>> ListarAsync(SolicitudDePagina pagina, CancellationToken ct);

    void Agregar(Serie serie);
}
