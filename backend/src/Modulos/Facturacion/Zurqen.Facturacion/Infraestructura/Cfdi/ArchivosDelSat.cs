using System.Net;
using System.Xml;

namespace Zurqen.Facturacion.Infraestructura.Cfdi;

/// <summary>
/// Los XSD y XSLT del SAT, desde la copia que va en el programa (S3, D12): facturar no depende de que su sitio responda.
/// </summary>
internal sealed class ArchivosDelSat : XmlResolver
{
    public const string EsquemaDelCfdi = "http://www.sat.gob.mx/sitio_internet/cfd/4/cfdv40.xsd";

    public const string CadenaOriginal =
        "http://www.sat.gob.mx/sitio_internet/cfd/4/cadenaoriginal_4_0/cadenaoriginal_4_0.xslt";

    private const string Sitio = "http://www.sat.gob.mx/sitio_internet/cfd/";

    private static readonly string[] Nombres =
        ["cfdv40.xsd", "tdCFDI.xsd", "catCFDI.xsd", "cadenaoriginal_4_0.xslt", "utilerias.xslt"];

    public override ICredentials Credentials
    {
        set => throw new NotSupportedException("No se conecta a ningún lado.");
    }

    /// <summary>Un lector del archivo, que resuelve también aquí lo que el archivo incluya.</summary>
    public XmlReader Leer(string direccion) =>
        XmlReader.Create(Abrir(new Uri(direccion)), new XmlReaderSettings { XmlResolver = this, CloseInput = true }, direccion);

    public override object GetEntity(Uri absoluteUri, string? role, Type? ofObjectToReturn) => Abrir(absoluteUri);

    private static Stream Abrir(Uri direccion)
    {
        var nombre = Path.GetFileName(direccion.AbsolutePath);
        if (Nombres.Contains(nombre))
        {
            return typeof(ArchivosDelSat).Assembly.GetManifestResourceStream(nombre)!;
        }

        // Las plantillas de los complementos: ningún CFDI de ZURQEN los lleva todavía, así que no aportan nada a la cadena.
        return direccion.AbsoluteUri.StartsWith(Sitio, StringComparison.Ordinal) && nombre.EndsWith(".xslt", StringComparison.Ordinal)
            ? new MemoryStream("""<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform"/>"""u8.ToArray())
            : throw new XmlException($"{direccion} no está entre los archivos del SAT que lleva el programa.");
    }
}
