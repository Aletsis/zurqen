namespace Zurqen.Compartido.Dominio;

/// <summary>
/// Cómo está instalado ZURQEN (RNF-SEG-06). Lo fija solo la configuración del servidor (<c>Zurqen:Instalacion</c>),
/// nunca la petición, y la base guarda el modo con que se instaló.
/// </summary>
public enum ModoDeInstalacion
{
    /// <summary>Un solo dueño y sus empresas, aunque se entre desde internet; así es la V1.</summary>
    Dedicada,

    /// <summary>Varias empresas sin relación entre sí en el mismo servidor (SaaS).</summary>
    Compartida,
}
