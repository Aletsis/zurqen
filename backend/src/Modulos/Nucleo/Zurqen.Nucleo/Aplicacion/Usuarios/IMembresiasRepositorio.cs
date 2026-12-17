using Zurqen.Compartido.Aplicacion;
using Zurqen.Nucleo.Dominio.Usuarios;

namespace Zurqen.Nucleo.Aplicacion.Usuarios;

/// <summary>Una persona con su membresía en la empresa activa.</summary>
public sealed record PersonaDeLaEmpresa(Usuario Usuario, Membresia Membresia);

/// <summary>Membresías visibles: las de la empresa activa y las de la persona con sesión.</summary>
public interface IMembresiasRepositorio
{
    Task<Membresia?> ObtenerAsync(Guid empresaId, Guid usuarioId, CancellationToken ct);

    /// <summary>Membresías activas de la persona, en orden de alta.</summary>
    Task<IReadOnlyList<Membresia>> ListarActivasAsync(Guid usuarioId, CancellationToken ct);

    /// <summary>
    /// Las personas de la empresa, activas o no, por id de persona. Se filtra por <paramref name="empresaId"/> aunque
    /// RLS ya lo haga, porque RLS también deja ver las membresías propias en otras empresas.
    /// </summary>
    Task<IReadOnlyList<PersonaDeLaEmpresa>> ListarPersonasAsync(
        Guid empresaId, SolicitudDePagina pagina, CancellationToken ct);

    /// <summary>
    /// Bloquea la función de Dirección (<paramref name="funcionId"/>) hasta guardar y regresa los ids de las personas
    /// con membresía activa que la tienen, leídos después del bloqueo (S1, PR 7).
    /// </summary>
    Task<IReadOnlySet<Guid>> BloquearDireccionAsync(Guid funcionId, CancellationToken ct);

    /// <summary>
    /// Si la persona, que tiene membresía en la empresa activa, también la tiene en otra. RLS no deja ver esas
    /// membresías: lo responde una función <c>SECURITY DEFINER</c> que no dice cuáles son.
    /// </summary>
    Task<bool> TieneOtrasEmpresasAsync(Guid usuarioId, CancellationToken ct);

    /// <summary>
    /// Si otra persona de la empresa, activa o desactivada, ya tiene ese número de empleado (RF-NUC-11).
    /// <paramref name="exceptoUsuarioId"/>: la persona que se edita, que puede conservar el suyo.
    /// </summary>
    Task<bool> ExisteNumeroDeEmpleadoAsync(
        Guid empresaId, NumeroDeEmpleado numero, Guid? exceptoUsuarioId, CancellationToken ct);

    void Agregar(Membresia membresia);
}
