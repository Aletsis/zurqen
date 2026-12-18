using Zurqen.Compartido.Aplicacion;
using Zurqen.Nucleo.Aplicacion.Funciones;
using Zurqen.Nucleo.Aplicacion.Usuarios;
using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Dominio.Funciones;
using Zurqen.Nucleo.Dominio.Permisos;
using Zurqen.Nucleo.Dominio.Usuarios;

namespace Zurqen.Nucleo.Aplicacion.Permisos;

/// <summary>
/// Lo que la persona de la petición puede hacer en la empresa activa (RF-NUC-02 y RF-NUC-03). Se arma en cada
/// petición, no viaja en la cookie: un cambio de funciones o de permisos aplica en el siguiente clic.
/// </summary>
public sealed record AccesoDeLaSesion(Usuario Usuario, Membresia Membresia, MatrizDePermisos Matriz)
{
    /// <summary>La persona y su membresía siguen activas.</summary>
    public bool Vigente => Usuario.Activo && Membresia.Activa;

    /// <summary>Sus funciones en la empresa, en <see cref="Funcion.EnOrden"/>.</summary>
    public IReadOnlyList<Funcion> Funciones => Matriz.Funciones.Where(f => Membresia.Tiene(f.Id)).ToList();

    /// <summary>En el orden del catálogo.</summary>
    public IReadOnlyList<Permiso> Permisos => Matriz.PermisosDe(Membresia.FuncionIds);

    public bool SegundoFactorObligatorio => ReglaDeSegundoFactor.EsObligatorio(Funciones);

    public bool DebeActivarSegundoFactor => ReglaDeSegundoFactor.DebeActivar(Usuario, Funciones);

    public bool Puede(Permiso permiso) => Vigente && Permisos.Contains(permiso);
}

public interface IAccesoActual
{
    /// <summary>null sin sesión, sin empresa activa o si la persona no tiene membresía en ella.</summary>
    Task<AccesoDeLaSesion?> ObtenerAsync(CancellationToken ct);
}

/// <summary>
/// Lee a la persona, su membresía, las funciones y los ajustes de la empresa con RLS, una vez por petición aunque lo
/// pidan varios requisitos de autorización.
/// </summary>
public sealed class AccesoActual(
    IUsuarioActual usuarioActual,
    IEmpresaActual empresaActual,
    IUsuariosRepositorio usuarios,
    IMembresiasRepositorio membresias,
    IFuncionesRepositorio funciones,
    IAjustesDePermisoRepositorio ajustes,
    IPermisosDisponibles disponibles)
    : IAccesoActual
{
    private (Guid UsuarioId, Guid EmpresaId, AccesoDeLaSesion? Acceso)? leido;

    public async Task<AccesoDeLaSesion?> ObtenerAsync(CancellationToken ct)
    {
        if (usuarioActual.UsuarioId is not { } usuarioId || empresaActual.EmpresaId is not { } empresaId)
        {
            return null;
        }

        if (leido is { } previo && previo.UsuarioId == usuarioId && previo.EmpresaId == empresaId)
        {
            return previo.Acceso;
        }

        var acceso = await LeerAsync(usuarioId, empresaId, ct);
        leido = (usuarioId, empresaId, acceso);
        return acceso;
    }

    private async Task<AccesoDeLaSesion?> LeerAsync(Guid usuarioId, Guid empresaId, CancellationToken ct)
    {
        var usuario = await usuarios.ObtenerAsync(usuarioId, ct);
        var membresia = await membresias.ObtenerAsync(empresaId, usuarioId, ct);
        if (usuario is null || membresia is null)
        {
            return null;
        }

        var matriz = MatrizDePermisos.De(
            await disponibles.ObtenerAsync(ct), await funciones.ListarAsync(ct), await ajustes.ListarAsync(ct));
        return new AccesoDeLaSesion(usuario, membresia, matriz);
    }
}
