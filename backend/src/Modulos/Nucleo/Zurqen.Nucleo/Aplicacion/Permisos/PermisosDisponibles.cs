using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Contratos.Modulos;
using Zurqen.Nucleo.Dominio.Permisos;

namespace Zurqen.Nucleo.Aplicacion.Permisos;

/// <summary>Los permisos que cuentan en la empresa activa (RF-NUC-03, RF-NUC-13).</summary>
public interface IPermisosDisponibles
{
    Task<IReadOnlyList<DeclaracionDePermiso>> ObtenerAsync(CancellationToken ct);
}

/// <summary>Los de los módulos base y los de los módulos activos en la empresa.</summary>
public sealed class PermisosDisponibles(CatalogoDePermisos catalogo, IModulosActivos modulosActivos)
    : IPermisosDisponibles
{
    public async Task<IReadOnlyList<DeclaracionDePermiso>> ObtenerAsync(CancellationToken ct) =>
        catalogo.Disponibles((await modulosActivos.ObtenerAsync(ct)).ToHashSet());
}
