using Zurqen.Comercial.Dominio.Clientes;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio;

namespace Zurqen.Comercial.Aplicacion.Clientes;

/// <summary>Clientes de la empresa activa. El filtro por empresa lo aplica RLS, no el repositorio.</summary>
public interface IClientesRepositorio
{
    /// <summary>
    /// Activo o dado de baja, con sus direcciones. Solo para leer: los cambios al cliente que regresa no se guardan.
    /// </summary>
    Task<Cliente?> ObtenerAsync(Guid id, CancellationToken ct);

    /// <summary>
    /// Solo si está activo, con sus direcciones, y en seguimiento: sus cambios se guardan con la unidad de trabajo.
    /// </summary>
    Task<Cliente?> ObtenerActivoParaCambiarAsync(Guid id, CancellationToken ct);

    /// <summary>
    /// Lee hasta <see cref="SolicitudDePagina.CantidadALeer"/> clientes activos cuyo nombre, RFC o nombre fiscal contiene cada una de las
    /// <paramref name="palabras"/>, en orden de alta.
    /// </summary>
    Task<IReadOnlyList<Cliente>> ListarActivosAsync(
        IReadOnlyList<string> palabras, SolicitudDePagina pagina, CancellationToken ct);

    /// <summary>Si otro cliente activo, distinto de <paramref name="exceptoId"/>, ya tiene el RFC.</summary>
    Task<bool> ExisteRfcActivoAsync(Rfc rfc, Guid? exceptoId, CancellationToken ct);

    void Agregar(Cliente cliente);

    /// <summary>Una dirección que se le acaba de agregar a un cliente en seguimiento.</summary>
    void AgregarDireccion(DireccionDeCliente direccion);
}
