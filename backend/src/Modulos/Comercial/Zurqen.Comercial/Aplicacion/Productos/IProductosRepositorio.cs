using Zurqen.Comercial.Dominio.Productos;
using Zurqen.Compartido.Aplicacion;

namespace Zurqen.Comercial.Aplicacion.Productos;

/// <summary>Productos de la empresa activa. El filtro por empresa lo aplica RLS, no el repositorio.</summary>
public interface IProductosRepositorio
{
    /// <summary>Activos o dados de baja, sin un orden definido. Solo para leer: sus cambios no se guardan.</summary>
    Task<IReadOnlyList<Producto>> ObtenerAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct);

    /// <summary>Solo si está activo, y en seguimiento: sus cambios se guardan con la unidad de trabajo.</summary>
    Task<Producto?> ObtenerActivoParaCambiarAsync(Guid id, CancellationToken ct);

    /// <summary>
    /// Lee hasta <see cref="SolicitudDePagina.CantidadALeer"/> productos activos cuyo número de identificación, descripción
    /// o clave del SAT contiene cada una de las <paramref name="palabras"/>, en orden de alta.
    /// </summary>
    Task<IReadOnlyList<Producto>> ListarActivosAsync(
        IReadOnlyList<string> palabras, SolicitudDePagina pagina, CancellationToken ct);

    void Agregar(Producto producto);
}
