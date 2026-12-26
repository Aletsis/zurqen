using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Xml.Linq;
using Zurqen.Facturacion.Dominio.Cfdi;

namespace Zurqen.Facturacion.Infraestructura.Pac.Facturama;

/// <summary>
/// El JSON con que Facturama crea un CFDI 4.0 (<c>POST /3/cfdis</c>), desde el mismo CFDI que generaría ZURQEN. El emisor no va:
/// Facturama usa el de la cuenta. Serie, folio y fecha siempre van, porque así reconoce una operación repetida.
/// </summary>
internal static class SolicitudDeFacturama
{
    /// <summary>"Factura" en su catálogo de nombres, que solo se ve en su PDF.</summary>
    private const string Factura = "1";

    /// <summary>Lo que no lleva la factura, como el periodo de las que no son globales, no se manda.</summary>
    private static readonly JsonSerializerOptions SinNulos = new() { DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull };

    private static XNamespace Cfdi => XmlDelCfdi.EspacioDeNombres;

    public static byte[] Generar(XDocument cfdi)
    {
        var comprobante = cfdi.Root!;
        var receptor = comprobante.Element(Cfdi + "Receptor")!;
        return JsonSerializer.SerializeToUtf8Bytes(new
        {
            NameId = Factura,
            CfdiType = Texto(comprobante, "TipoDeComprobante"),
            Serie = Texto(comprobante, "Serie"),
            Folio = Texto(comprobante, "Folio"),
            Date = Texto(comprobante, "Fecha"),
            ExpeditionPlace = Texto(comprobante, "LugarExpedicion"),
            Exportation = Texto(comprobante, "Exportacion"),
            Currency = Texto(comprobante, "Moneda"),
            PaymentForm = Texto(comprobante, "FormaPago"),
            PaymentMethod = Texto(comprobante, "MetodoPago"),
            GlobalInformation = comprobante.Element(Cfdi + "InformacionGlobal") is { } global
                ? new { Periodicity = Texto(global, "Periodicidad"), Months = Texto(global, "Meses"), Year = Texto(global, "Año") }
                : null,
            Receiver = new
            {
                Rfc = Texto(receptor, "Rfc"),
                Name = Texto(receptor, "Nombre"),
                CfdiUse = Texto(receptor, "UsoCFDI"),
                FiscalRegime = Texto(receptor, "RegimenFiscalReceptor"),
                TaxZipCode = Texto(receptor, "DomicilioFiscalReceptor"),
            },
            Items = comprobante.Elements(Cfdi + "Conceptos").Elements().Select(Partida).ToList(),
        }, SinNulos);
    }

    private static Dictionary<string, object> Partida(XElement concepto)
    {
        var importe = Numero(concepto, "Importe");
        var descuento = Numero(concepto, "Descuento");
        var impuestos = concepto.Elements(Cfdi + "Impuestos").Elements().Elements().Select(Impuesto).ToList();
        var partida = new Dictionary<string, object>
        {
            ["ProductCode"] = Texto(concepto, "ClaveProdServ"),
            ["Description"] = Texto(concepto, "Descripcion"),
            ["UnitCode"] = Texto(concepto, "ClaveUnidad"),
            ["UnitPrice"] = Numero(concepto, "ValorUnitario"),
            ["Quantity"] = Numero(concepto, "Cantidad"),
            ["Subtotal"] = importe,
            ["TaxObject"] = Texto(concepto, "ObjetoImp"),
            ["Total"] = importe - descuento + impuestos.Sum(i => i.IsRetention ? -i.Total : i.Total),
        };
        if (concepto.Attribute("NoIdentificacion") is { } numero)
        {
            partida["IdentificationNumber"] = numero.Value;
        }

        if (descuento > 0m)
        {
            partida["Discount"] = descuento;
        }

        if (impuestos.Count > 0)
        {
            partida["Taxes"] = impuestos;
        }

        return partida;
    }

    private sealed record ImpuestoDeFacturama(string Name, decimal Base, decimal Rate, decimal Total, bool IsRetention);

    private static ImpuestoDeFacturama Impuesto(XElement impuesto)
    {
        var retencion = impuesto.Name.LocalName == "Retencion";
        var nombre = (Texto(impuesto, "Impuesto"), Texto(impuesto, "TipoFactor"), retencion) switch
        {
            ("002", "Tasa", false) => "IVA",
            ("002", "Exento", false) => "IVA Exento",
            ("002", "Tasa", true) => "IVA RET",
            ("001", "Tasa", true) => "ISR",
            var otro => throw new NotSupportedException($"Falta decir cómo se le manda a Facturama el impuesto {otro}."),
        };
        return new ImpuestoDeFacturama(
            nombre, Numero(impuesto, "Base"), Numero(impuesto, "TasaOCuota"), Numero(impuesto, "Importe"), retencion);
    }

    private static string Texto(XElement de, string atributo) => de.Attribute(atributo)!.Value;

    /// <summary>Un exento no lleva tasa ni importe, y a Facturama se le mandan en cero.</summary>
    private static decimal Numero(XElement de, string atributo) =>
        de.Attribute(atributo) is { } a ? decimal.Parse(a.Value, CultureInfo.InvariantCulture) : 0m;
}
