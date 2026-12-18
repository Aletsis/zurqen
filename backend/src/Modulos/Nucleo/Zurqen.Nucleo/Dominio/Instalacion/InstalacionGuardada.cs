using Zurqen.Compartido.Dominio;

namespace Zurqen.Nucleo.Dominio.Instalacion;

/// <summary>
/// El modo con que se instaló ZURQEN (RNF-SEG-06), en una tabla global de una sola fila: no es de ninguna empresa.
/// Se fija la primera vez que arranca un host; desde entonces el servidor no arranca si la configuración dice otro,
/// y solo el comando <c>cambiar-modo-de-instalacion</c> del Worker lo cambia.
/// </summary>
public sealed class InstalacionGuardada
{
    /// <summary>La única fila; la base rechaza cualquier otra.</summary>
    public const short IdUnico = 1;

    private InstalacionGuardada()
    {
    }

    public short Id { get; private set; } = IdUnico;

    public ModoDeInstalacion Modo { get; private set; }

    /// <summary>Cuándo arrancó ZURQEN por primera vez con esta base.</summary>
    public DateTimeOffset FijadaEn { get; private set; }

    /// <summary>Cuándo se cambió el modo por última vez con el comando del Worker; null si nunca.</summary>
    public DateTimeOffset? ModoCambiadoEn { get; private set; }

    public static InstalacionGuardada Fijar(ModoDeInstalacion modo, DateTimeOffset ahora) =>
        new() { Modo = modo, FijadaEn = ahora };

    /// <summary>
    /// Cambia el modo; pedir el mismo es un error, para que quien corre el comando sepa que no hizo nada.
    /// </summary>
    public Resultado CambiarModo(ModoDeInstalacion nuevo, DateTimeOffset ahora)
    {
        if (nuevo == Modo)
        {
            return new ErrorDeRegla($"La instalación ya es {Nombre(nuevo)}; no se cambió nada.");
        }

        Modo = nuevo;
        ModoCambiadoEn = ahora;
        return Resultado.Exito();
    }

    /// <summary>Cómo se escribe el modo en los mensajes: el nombre que se pone en <c>Zurqen:Instalacion</c>.</summary>
    public static string Nombre(ModoDeInstalacion modo) => modo.ToString();
}
