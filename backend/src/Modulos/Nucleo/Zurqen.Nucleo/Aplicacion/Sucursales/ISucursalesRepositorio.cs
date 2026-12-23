using Zurqen.Compartido.Aplicacion;
using Zurqen.Nucleo.Dominio.Sucursales;

namespace Zurqen.Nucleo.Aplicacion.Sucursales;

/// <summary>Sucursales de la empresa activa. El filtro por empresa lo aplica RLS, no el repositorio.</summary>
public interface ISucursalesRepositorio
{
    /// <summary>Solo para leer: los cambios a la sucursal que regresa no se guardan.</summary>
    Task<Sucursal?> ObtenerAsync(Guid id, CancellationToken ct);

    /// <summary>En seguimiento: sus cambios se guardan con la unidad de trabajo.</summary>
    Task<Sucursal?> ObtenerParaCambiarAsync(Guid id, CancellationToken ct);

    /// <summary>Lee hasta <see cref="SolicitudDePagina.CantidadALeer"/> sucursales, activas o no, en orden de alta.</summary>
    Task<IReadOnlyList<Sucursal>> ListarAsync(SolicitudDePagina pagina, CancellationToken ct);

    /// <summary>Solo para leer; todas las activas, en orden de alta.</summary>
    Task<IReadOnlyList<Sucursal>> ListarActivasAsync(CancellationToken ct);

    /// <summary>Si otra sucursal, distinta de <paramref name="exceptoId"/>, ya usa la clave.</summary>
    Task<bool> ExisteClaveAsync(string clave, Guid? exceptoId, CancellationToken ct);

    /// <summary>
    /// Espera a que termine cualquier otro cambio de estado en la empresa y bloquea los siguientes hasta guardar. Va
    /// antes de leer: dos bajas simultáneas no deben dejar a la empresa sin sucursal activa.
    /// </summary>
    Task BloquearEstadosAsync(CancellationToken ct);

    Task<bool> HayOtraActivaAsync(Guid id, CancellationToken ct);

    void Agregar(Sucursal sucursal);
}
