namespace Zurqen.Compartido.Dominio;

/// <summary>
/// Plantillas de función que reciben un permiso sin que la empresa lo ajuste (RF-NUC-03). Dirección los recibe todos
/// siempre, así que no aparece aquí.
/// </summary>
[Flags]
public enum PlantillasConPermiso
{
    Ninguna = 0,
    Ventas = 1,
    Administracion = 2,
}

/// <summary>
/// Un permiso tal como lo publica su módulo (RNF-MAN-03): cómo lo presenta Configuración › Funciones y permisos y qué
/// plantillas lo tienen por omisión.
/// </summary>
/// <param name="Grupo">La pantalla agrupa los permisos por este texto, por ejemplo "Usuarios y seguridad".</param>
/// <param name="Nombre">Como lo lee la persona, por ejemplo "Ver la bitácora".</param>
/// <param name="Descripcion">Qué permite, en una oración con punto final.</param>
public sealed record DeclaracionDePermiso(
    Permiso Permiso,
    string Grupo,
    string Nombre,
    string Descripcion,
    PlantillasConPermiso PorOmision = PlantillasConPermiso.Ninguna);
