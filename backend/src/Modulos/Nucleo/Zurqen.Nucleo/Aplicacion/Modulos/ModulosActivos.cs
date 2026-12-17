using Zurqen.Compartido.Aplicacion;
using Zurqen.Nucleo.Contratos.Modulos;

namespace Zurqen.Nucleo.Aplicacion.Modulos;

/// <summary>
/// Lee los módulos de la empresa una vez por petición (los usan la sesión, los permisos y la política
/// <c>ModuloActivo</c>).
/// </summary>
public sealed class ModulosActivos(
    IEmpresaActual empresaActual, IModulosDeEmpresaRepositorio modulos, ReglasDeModulos reglas)
    : IModulosActivos
{
    private Task<IReadOnlyList<string>>? leidos;

    public Task<IReadOnlyList<string>> ObtenerAsync(CancellationToken ct) => leidos ??= LeerAsync(ct);

    private async Task<IReadOnlyList<string>> LeerAsync(CancellationToken ct)
    {
        if (empresaActual.EmpresaId is null)
        {
            return [];
        }

        var activados = await modulos.ListarAsync(ct);
        return reglas.Activos(activados.Where(m => m.Activo).Select(m => m.Clave));
    }
}
