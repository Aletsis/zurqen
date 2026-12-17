using Zurqen.Compartido.Dominio.CatalogosSat;
using Zurqen.Compartido.Dominio;

namespace Zurqen.Fiscal.Dominio.Catalogos;

/// <summary>
/// Constancia de una importación de un catálogo (RF-FIS-01): qué versión del SAT se cargó, de qué archivo y qué cambió.
/// Los catálogos son globales, así que la importación no va a la bitácora de ninguna empresa; esta tabla es su registro.
/// </summary>
public sealed class ImportacionDeCatalogo : Entidad
{
    private ImportacionDeCatalogo(
        CatalogoSat catalogo,
        string version,
        string revision,
        DateOnly? publicadoEl,
        string archivo,
        int filas,
        int nuevas,
        int cambiadas)
    {
        Catalogo = catalogo;
        Version = version;
        Revision = revision;
        PublicadoEl = publicadoEl;
        Archivo = archivo;
        Filas = filas;
        Nuevas = nuevas;
        Cambiadas = cambiadas;
    }

    public CatalogoSat Catalogo { get; private set; }

    /// <summary>"Versión catálogo" del SAT.</summary>
    public string Version { get; private set; }

    /// <summary>"Revisión catálogo" del SAT.</summary>
    public string Revision { get; private set; }

    /// <summary>"Fecha publicación de catálogo"; null si el SAT la dejó en cero.</summary>
    public DateOnly? PublicadoEl { get; private set; }

    /// <summary>Nombre del archivo, sin la carpeta.</summary>
    public string Archivo { get; private set; }

    public int Filas { get; private set; }

    public int Nuevas { get; private set; }

    public int Cambiadas { get; private set; }

    public static ImportacionDeCatalogo Registrar(CatalogoLeido leido, string archivo, int nuevas, int cambiadas) =>
        new(
            leido.Catalogo,
            leido.Version.Version,
            leido.Version.Revision,
            leido.Version.PublicadoEl,
            archivo,
            leido.Claves.Count,
            nuevas,
            cambiadas);
}
