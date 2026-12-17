namespace Zurqen.Nucleo.Contratos.Modulos;

/// <summary>
/// Los módulos activos en la empresa activa (RF-NUC-13), incluidos los base. Se leen en cada petición: activar o
/// desactivar aplica en el siguiente clic. Sin empresa activa no hay ninguno.
/// </summary>
public interface IModulosActivos
{
    /// <summary>Las claves, en el orden en que el host compone los módulos.</summary>
    Task<IReadOnlyList<string>> ObtenerAsync(CancellationToken ct);
}
