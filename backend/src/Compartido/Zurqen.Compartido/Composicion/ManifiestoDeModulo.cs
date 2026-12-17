using Zurqen.Compartido.Dominio;

namespace Zurqen.Compartido.Composicion;

/// <summary>
/// Lo que un módulo publica de sí mismo (RF-NUC-13, RNF-MAN-03): con esto el Núcleo arma el catálogo de módulos que
/// cada empresa activa, sin conocer a ninguno.
/// </summary>
/// <param name="Clave">Identificador del módulo y segmento de su ruta (<c>/api/v1/{Clave}</c>), en minúsculas.</param>
/// <param name="Nombre">Como lo ve la persona en Configuración › Módulos.</param>
/// <param name="Descripcion">Qué resuelve, en una oración.</param>
/// <param name="EsBase">Núcleo y Fiscal: siempre activos, no se pueden desactivar.</param>
/// <param name="Dependencias">
/// Claves de los módulos que deben estar activos para activar este. No incluye los módulos base, que siempre lo están.
/// </param>
/// <param name="Permisos">
/// Los permisos que exigen sus endpoints, en el orden en que se muestran. Solo cuentan en las empresas que tienen el
/// módulo activo.
/// </param>
public sealed record ManifiestoDeModulo(
    string Clave,
    string Nombre,
    string Descripcion,
    bool EsBase,
    IReadOnlyList<string> Dependencias,
    IReadOnlyList<DeclaracionDePermiso> Permisos);
