using System.Globalization;
using System.Xml.Linq;

namespace Zurqen.Facturacion.Dominio.Cfdi;

/// <summary>
/// Si dos CFDI de ingreso dicen lo mismo, aunque uno escriba "100" y el otro "100.00" o lleve datos opcionales de más. Es lo que
/// revisa que un PAC que arma el CFDI haya timbrado la factura que se le pidió (RF-FAC-03).
/// </summary>
internal static class ComparacionDeCfdi
{
    private static XNamespace Cfdi => XmlDelCfdi.EspacioDeNombres;

    /// <summary>En qué no coinciden, para quien lee el mensaje; vacía si dicen lo mismo.</summary>
    public static IReadOnlyList<string> Diferencias(XElement recibido, XElement esperado)
    {
        var (uno, otro) = (Resumen(recibido), Resumen(esperado));
        return [.. uno.Zip(otro).Where(par => par.First.Valor != par.Second.Valor).Select(par => par.First.Que)];
    }

    private static List<(string Que, string Valor)> Resumen(XElement cfdi)
    {
        var emisor = cfdi.Element(Cfdi + "Emisor");
        var global = cfdi.Element(Cfdi + "InformacionGlobal");
        var receptor = cfdi.Element(Cfdi + "Receptor");
        return
        [
            ("tipo de comprobante", Texto(cfdi, "TipoDeComprobante")),
            ("folio", Texto(cfdi, "Serie") + "|" + Texto(cfdi, "Folio")),
            ("fecha", Texto(cfdi, "Fecha")),
            ("lugar de expedición", Texto(cfdi, "LugarExpedicion")),
            ("RFC de la empresa", Texto(emisor, "Rfc")),
            ("RFC del cliente", Texto(receptor, "Rfc")),
            ("uso del CFDI", Texto(receptor, "UsoCFDI")),
            ("forma y método de pago", Texto(cfdi, "FormaPago") + "|" + Texto(cfdi, "MetodoPago")),
            ("periodo", Texto(global, "Periodicidad") + "|" + Texto(global, "Meses") + "|" + Texto(global, "Año")),
            ("moneda", Texto(cfdi, "Moneda")),
            ("partidas", string.Join('\n', cfdi.Elements(Cfdi + "Conceptos").Elements(Cfdi + "Concepto").Select(Partida))),
            ("impuestos", Impuestos(cfdi)),
            ("subtotal", Numero(cfdi, "SubTotal")),
            ("descuento", Numero(cfdi, "Descuento")),
            ("total", Numero(cfdi, "Total")),
        ];
    }

    private static string Partida(XElement concepto) => string.Join(
        '|',
        Texto(concepto, "ClaveProdServ"),
        Texto(concepto, "NoIdentificacion"),
        Numero(concepto, "Cantidad"),
        Texto(concepto, "ClaveUnidad"),
        Texto(concepto, "Descripcion"),
        Numero(concepto, "ValorUnitario"),
        Numero(concepto, "Importe"),
        Numero(concepto, "Descuento"),
        Texto(concepto, "ObjetoImp"),
        Impuestos(concepto));

    /// <summary>Los de una partida o los del CFDI, en cualquier orden.</summary>
    private static string Impuestos(XElement de) => string.Join(
        ';',
        de.Elements(Cfdi + "Impuestos").Elements().Elements()
            .Select(i => string.Join(
                '|',
                i.Name.LocalName,
                Texto(i, "Impuesto"),
                Texto(i, "TipoFactor"),
                Numero(i, "TasaOCuota"),
                Numero(i, "Base"),
                Numero(i, "Importe")))
            .Order(StringComparer.Ordinal));

    /// <summary>Sin espacios de más: el SAT los junta al firmar.</summary>
    private static string Texto(XElement? de, string atributo) => string.Join(
        ' ', (de?.Attribute(atributo)?.Value ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    /// <summary>Sin ceros a la derecha. Lo que no está vale cero.</summary>
    private static string Numero(XElement de, string atributo) =>
        de.Attribute(atributo) is { } a
            ? decimal.Parse(a.Value, NumberStyles.Number, CultureInfo.InvariantCulture)
                .ToString("0.############", CultureInfo.InvariantCulture)
            : "0";
}
