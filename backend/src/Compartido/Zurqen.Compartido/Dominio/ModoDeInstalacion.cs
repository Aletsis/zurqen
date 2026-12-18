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

/// <summary>Lee el modo como se escribe en la configuración y en los comandos del Worker.</summary>
public static class ModosDeInstalacion
{
    /// <summary>
    /// El modo con ese nombre, sin importar mayúsculas ni espacios a los lados; null si no es ninguno. Solo acepta los
    /// nombres: Enum.TryParse también aceptaría números ("1") y listas ("Dedicada,Compartida").
    /// </summary>
    public static ModoDeInstalacion? Interpretar(string? valor) =>
        Enum.GetNames<ModoDeInstalacion>()
            .SingleOrDefault(n => string.Equals(n, valor?.Trim(), StringComparison.OrdinalIgnoreCase))
            is { } nombre
            ? Enum.Parse<ModoDeInstalacion>(nombre)
            : null;
}
