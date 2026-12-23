using Zurqen.Compartido.Aplicacion;
using Zurqen.Nucleo.Contratos.Folios;
using Zurqen.Nucleo.Dominio.Series;

namespace Zurqen.Nucleo.Aplicacion.Series;

/// <summary>Series de la empresa activa. El filtro por empresa lo aplica RLS, no el repositorio.</summary>
public interface ISeriesRepositorio
{
    /// <summary>Solo para leer: los cambios a la serie que regresa no se guardan.</summary>
    Task<Serie?> ObtenerAsync(Guid id, CancellationToken ct);

    /// <summary>
    /// En seguimiento y bloqueada hasta guardar: espera a que termine quien esté tomando un folio, para no cambiar el
    /// prefijo de un documento que se está guardando.
    /// </summary>
    Task<Serie?> ObtenerParaCambiarAsync(Guid id, CancellationToken ct);

    /// <summary>Si otra serie, distinta de <paramref name="exceptoId"/>, ya usa el prefijo en ese tipo de documento.</summary>
    Task<bool> ExisteAsync(TipoDocumento tipoDocumento, Prefijo prefijo, Guid? exceptoId, CancellationToken ct);

    /// <summary>
    /// Lee hasta <see cref="SolicitudDePagina.CantidadALeer"/> series, activas o no, en orden de alta; de una sucursal si
    /// se indica.
    /// </summary>
    Task<IReadOnlyList<Serie>> ListarAsync(Guid? sucursalId, SolicitudDePagina pagina, CancellationToken ct);

    /// <summary>Solo para leer; todas las activas de ese tipo, en orden de alta.</summary>
    Task<IReadOnlyList<Serie>> ListarActivasAsync(TipoDocumento tipoDocumento, CancellationToken ct);

    /// <summary>
    /// Espera a que termine cualquier otro cambio de series en la empresa y bloquea los siguientes hasta guardar; no
    /// detiene la toma de folios. Va antes de leer: cuál es la predeterminada depende de varias filas.
    /// </summary>
    Task BloquearCambiosAsync(CancellationToken ct);

    /// <summary>Solo para leer; null si la sucursal no tiene series activas de ese tipo.</summary>
    Task<Serie?> ObtenerPredeterminadaAsync(Guid sucursalId, TipoDocumento tipoDocumento, CancellationToken ct);

    /// <summary>Si la sucursal tiene otra serie activa del mismo tipo.</summary>
    Task<bool> HayOtraActivaAsync(Serie serie, CancellationToken ct);

    /// <summary>
    /// Quita la marca en ese momento, dentro de la transacción: la base no admite dos predeterminadas ni por un instante.
    /// </summary>
    Task QuitarPredeterminadaAsync(Guid id, CancellationToken ct);

    void Agregar(Serie serie);
}
