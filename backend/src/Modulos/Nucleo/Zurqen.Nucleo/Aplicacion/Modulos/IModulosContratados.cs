namespace Zurqen.Nucleo.Aplicacion.Modulos;

/// <summary>
/// Si la empresa puede activar un módulo según lo que contrató (RF-NUC-16). En el S2 solo existe la instalación
/// dedicada, donde todo está contratado; el SaaS sumará los paquetes y los módulos sueltos.
/// </summary>
public interface IModulosContratados
{
    Task<bool> IncluyeAsync(string clave, CancellationToken ct);
}

/// <summary>En una instalación dedicada la empresa es dueña del servidor: puede activar cualquier módulo.</summary>
public sealed class TodosLosModulosContratados : IModulosContratados
{
    public Task<bool> IncluyeAsync(string clave, CancellationToken ct) => Task.FromResult(true);
}
