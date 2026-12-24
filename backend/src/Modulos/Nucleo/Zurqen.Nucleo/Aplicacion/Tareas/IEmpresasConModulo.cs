namespace Zurqen.Nucleo.Aplicacion.Tareas;

/// <summary>
/// Las empresas que tienen activo un módulo (S3, D4). Es lo único que se puede saber de todas sin una empresa activa, y solo sus
/// ids: para leer o cambiar algo de cada una hay que ponerla como activa.
/// </summary>
public interface IEmpresasConModulo
{
    Task<IReadOnlyList<Guid>> ListarAsync(string modulo, CancellationToken ct);
}
