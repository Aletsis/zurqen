namespace Zurqen.Compartido.Aplicacion.Cifrado;

/// <summary>
/// Las llaves maestras del servidor (S2, D5): hoy vienen de la configuración; después pueden venir de un gestor de
/// secretos en la nube.
/// </summary>
public interface IProveedorLlaves
{
    /// <summary>La versión con la que se cifra lo nuevo.</summary>
    int VersionActual { get; }

    /// <summary>La llave de 256 bits de una versión, actual o anterior. Que no exista es una falla del servidor.</summary>
    ReadOnlyMemory<byte> Obtener(int version);
}
