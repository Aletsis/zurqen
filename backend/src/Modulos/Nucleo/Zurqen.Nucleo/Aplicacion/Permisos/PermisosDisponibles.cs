using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Dominio.Permisos;

namespace Zurqen.Nucleo.Aplicacion.Permisos;

/// <summary>Los permisos que cuentan en la empresa activa (RF-NUC-03, RF-NUC-13).</summary>
public interface IPermisosDisponibles
{
    Task<IReadOnlyList<DeclaracionDePermiso>> ObtenerAsync(CancellationToken ct);
}

/// <summary>Mientras no se puedan activar módulos, cuentan los de todos los módulos que compone el host.</summary>
public sealed class PermisosDisponibles(CatalogoDePermisos catalogo) : IPermisosDisponibles
{
    public Task<IReadOnlyList<DeclaracionDePermiso>> ObtenerAsync(CancellationToken ct) =>
        Task.FromResult(catalogo.Todos);
}
