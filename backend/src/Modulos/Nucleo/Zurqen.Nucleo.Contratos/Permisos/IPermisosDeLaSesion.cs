using Zurqen.Compartido.Dominio;

namespace Zurqen.Nucleo.Contratos.Permisos;

/// <summary>
/// Lo que puede hacer la persona de la petición, para las reglas que dependen de los datos (por ejemplo, cambiar un precio
/// dentro de una factura). Lo que depende solo del endpoint se declara con <c>RequerirPermiso</c>.
/// </summary>
public interface IPermisosDeLaSesion
{
    /// <summary>false sin sesión, sin empresa activa o si el módulo del permiso está inactivo.</summary>
    Task<bool> PuedeAsync(Permiso permiso, CancellationToken ct);
}
