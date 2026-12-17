using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Dominio.Instalacion;

namespace Zurqen.Nucleo.Aplicacion.Instalacion;

public interface IInstalacionRepositorio
{
    /// <summary>
    /// Guarda el modo si la base todavía no tiene uno y regresa la instalación guardada. Si la API y el Worker arrancan
    /// a la vez, el primero lo fija y el otro lee el suyo: nunca se pisa un modo ya guardado.
    /// </summary>
    Task<InstalacionGuardada> FijarSiFaltaAsync(ModoDeInstalacion modo, DateTimeOffset ahora, CancellationToken ct);

    /// <summary>La instalación, bloqueada hasta guardar; null si ningún host ha arrancado con esta base.</summary>
    Task<InstalacionGuardada?> ObtenerParaCambiarAsync(CancellationToken ct);

    void Agregar(InstalacionGuardada instalacion);
}
