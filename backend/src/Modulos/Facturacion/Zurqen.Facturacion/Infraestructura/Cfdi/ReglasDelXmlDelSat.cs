using System.Xml;
using System.Xml.Linq;
using System.Xml.Schema;
using System.Xml.Xsl;
using Zurqen.Facturacion.Aplicacion.Cfdi;

namespace Zurqen.Facturacion.Infraestructura.Cfdi;

/// <summary>
/// RF-FAC-02 con los archivos del SAT. Leerlos tarda (el de catálogos pesa 6 MB), así que se hace una sola vez, al crear el
/// servicio: nunca con un folio apartado.
/// </summary>
internal sealed class ReglasDelXmlDelSat : IReglasDelXml
{
    private readonly XmlSchemaSet esquemas = new();
    private readonly XslCompiledTransform cadenaOriginal = new();

    public ReglasDelXmlDelSat()
    {
        var archivos = new ArchivosDelSat();
        esquemas.XmlResolver = archivos;
        using (var esquema = archivos.Leer(ArchivosDelSat.EsquemaDelCfdi))
        {
            esquemas.Add(null, esquema);
        }

        esquemas.Compile();
        using var plantilla = archivos.Leer(ArchivosDelSat.CadenaOriginal);
        cadenaOriginal.Load(plantilla, XsltSettings.Default, archivos);
    }

    public string CadenaOriginal(XDocument cfdi)
    {
        using var salida = new StringWriter();
        using var lector = cfdi.CreateReader();
        cadenaOriginal.Transform(lector, null, salida);
        return salida.ToString();
    }

    public IReadOnlyList<string> Errores(XDocument cfdi)
    {
        var errores = new List<string>();
        // Una copia: validar anota el documento.
        new XDocument(cfdi).Validate(esquemas, (_, e) => errores.Add(e.Message));
        return errores;
    }
}
