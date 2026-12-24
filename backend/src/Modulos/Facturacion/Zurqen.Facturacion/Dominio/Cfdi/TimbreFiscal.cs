using System.Globalization;
using System.Xml;
using System.Xml.Linq;
using Zurqen.Compartido.Dominio;

namespace Zurqen.Facturacion.Dominio.Cfdi;

/// <summary>Los datos del timbre que el PAC agregó al CFDI, ya comprobado que es el mismo que se le mandó (RF-FAC-03).</summary>
/// <param name="Fecha">La de certificación, en la hora del centro de México, sin zona.</param>
/// <param name="RfcDelPac">El del proveedor que certificó.</param>
/// <param name="Xml">El CFDI con su timbre, byte por byte como lo regresó el PAC: es el documento legal.</param>
public sealed record TimbreFiscal(
    Guid Uuid, DateTime Fecha, string RfcDelPac, string SelloDelSat, string NumeroDeCertificadoDelSat, byte[] Xml)
{
    public const string EspacioDeNombres = "http://www.sat.gob.mx/TimbreFiscalDigital";

    private static XNamespace Cfdi => XmlDelCfdi.EspacioDeNombres;

    /// <summary>Lee el timbre y comprueba que lo demás no haya cambiado.</summary>
    /// <param name="recibido">Lo que regresó el PAC.</param>
    /// <param name="enviado">El XML sellado que se le mandó.</param>
    public static Resultado<TimbreFiscal> Leer(byte[] recibido, byte[] enviado)
    {
        try
        {
            var cfdi = Abrir(recibido);
            var complemento = cfdi.Root!.Element(Cfdi + "Complemento");
            var timbre = complemento?.Element(XNamespace.Get(EspacioDeNombres) + "TimbreFiscalDigital");
            if (timbre is null)
            {
                return new ErrorDeRegla("El PAC regresó un CFDI sin timbre.");
            }

            var original = Abrir(enviado);
            complemento!.Remove();
            if (timbre.Attribute("SelloCFD")?.Value != original.Root!.Attribute("Sello")?.Value
                || !XNode.DeepEquals(cfdi.Root, original.Root))
            {
                return new ErrorDeRegla("El PAC regresó un CFDI distinto del que se le mandó.");
            }

            return new TimbreFiscal(
                Guid.Parse(Atributo(timbre, "UUID")),
                DateTime.ParseExact(Atributo(timbre, "FechaTimbrado"), "yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture),
                Atributo(timbre, "RfcProvCertif"),
                Atributo(timbre, "SelloSAT"),
                Atributo(timbre, "NoCertificadoSAT"),
                recibido);
        }
        catch (Exception e) when (e is XmlException or FormatException)
        {
            return new ErrorDeRegla("El PAC regresó un CFDI que no se puede leer.");
        }
    }

    /// <summary>Sin los espacios entre nodos, que el PAC puede acomodar de otra forma.</summary>
    private static XDocument Abrir(byte[] xml)
    {
        using var lector = XmlReader.Create(
            new MemoryStream(xml), new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, IgnoreWhitespace = true });
        return XDocument.Load(lector);
    }

    private static string Atributo(XElement nodo, string nombre) =>
        nodo.Attribute(nombre)?.Value ?? throw new FormatException($"Falta {nombre} en el timbre.");
}
