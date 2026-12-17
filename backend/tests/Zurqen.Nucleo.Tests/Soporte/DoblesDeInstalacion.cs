using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Aplicacion.Instalacion;
using Zurqen.Nucleo.Dominio.Instalacion;

namespace Zurqen.Nucleo.Tests.Soporte;

/// <summary>La tabla de una fila en memoria; <see cref="Guardada"/> es lo que hay en la "base".</summary>
internal sealed class InstalacionEnMemoria(InstalacionGuardada? guardada = null) : IInstalacionRepositorio
{
    public InstalacionGuardada? Guardada { get; private set; } = guardada;

    public Task<InstalacionGuardada> FijarSiFaltaAsync(
        ModoDeInstalacion modo, DateTimeOffset ahora, CancellationToken ct)
    {
        Guardada ??= InstalacionGuardada.Fijar(modo, ahora);
        return Task.FromResult(Guardada);
    }

    public Task<InstalacionGuardada?> ObtenerParaCambiarAsync(CancellationToken ct) => Task.FromResult(Guardada);

    public void Agregar(InstalacionGuardada instalacion) =>
        Guardada = Guardada is null ? instalacion : throw new InvalidOperationException("Ya hay una instalación.");
}
