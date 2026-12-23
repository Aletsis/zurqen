using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Contratos.Permisos;

namespace Zurqen.Nucleo.Aplicacion.Permisos;

/// <summary>Lo que los demás módulos preguntan de la persona de la petición.</summary>
public sealed class PermisosDeLaSesion(IAccesoActual acceso) : IPermisosDeLaSesion
{
    public async Task<bool> PuedeAsync(Permiso permiso, CancellationToken ct) =>
        (await acceso.ObtenerAsync(ct))?.Puede(permiso) == true;
}
