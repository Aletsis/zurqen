using Zurqen.Nucleo.Dominio.Funciones;

namespace Zurqen.Nucleo.Aplicacion.Funciones;

/// <summary>Funciones de la empresa activa (RF-NUC-03).</summary>
public interface IFuncionesRepositorio
{
    /// <summary>Todas, en <see cref="Funcion.EnOrden"/>.</summary>
    Task<IReadOnlyList<Funcion>> ListarAsync(CancellationToken ct);

    /// <summary>
    /// Como <see cref="ListarAsync"/>, con la empresa bloqueada hasta guardar: dos cambios simultáneos no repiten un nombre.
    /// </summary>
    Task<IReadOnlyList<Funcion>> ListarParaCambiarAsync(CancellationToken ct);

    /// <summary>
    /// Las personas que la tienen, activas o no, con la función bloqueada hasta guardar: nadie la recibe mientras se elimina.
    /// </summary>
    Task<int> ContarPersonasAsync(Guid funcionId, CancellationToken ct);

    void Agregar(Funcion funcion);

    /// <summary>Se elimina con sus ajustes de permisos.</summary>
    void Quitar(Funcion funcion);
}
