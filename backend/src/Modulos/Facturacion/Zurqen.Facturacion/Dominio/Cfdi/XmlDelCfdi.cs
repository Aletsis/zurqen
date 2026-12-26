using System.Globalization;
using System.Xml.Linq;
using Zurqen.Compartido.Dominio;
using Zurqen.Facturacion.Dominio.Facturas;
using Zurqen.Fiscal.Contratos.Impuestos;

namespace Zurqen.Facturacion.Dominio.Cfdi;

/// <summary>Quien factura, como estaba al emitir.</summary>
public sealed record EmisorDeFactura(Rfc Rfc, string Nombre, string RegimenFiscal);

/// <summary>
/// El XML de un CFDI 4.0 de ingreso en pesos (RF-FAC-02), desde la copia que guarda la factura y nunca desde los catálogos
/// vivos. Todavía sin certificado ni sello.
/// </summary>
public static class XmlDelCfdi
{
    public const string EspacioDeNombres = "http://www.sat.gob.mx/cfd/4";

    private const string Esquema = "http://www.sat.gob.mx/sitio_internet/cfd/4/cfdv40.xsd";

    /// <summary>"No aplica" en <c>c_Exportacion</c>.</summary>
    private const string SinExportacion = "01";

    private static XNamespace Cfdi => EspacioDeNombres;

    private static XNamespace Xsi => "http://www.w3.org/2001/XMLSchema-instance";

    /// <param name="factura">Ya emitida: con su folio y su fecha, y con los datos fiscales de quien recibe.</param>
    /// <param name="emisor">La empresa.</param>
    public static XDocument Generar(Factura factura, EmisorDeFactura emisor)
    {
        var emision = factura.Emision ?? throw new ArgumentException("La factura todavía no se emite.", nameof(factura));
        var receptor = factura.Cliente.Receptor
            ?? throw new ArgumentException("El cliente no tiene datos fiscales.", nameof(factura));
        var documento = factura.Documento;

        return new XDocument(new XElement(
            Cfdi + "Comprobante",
            new XAttribute(XNamespace.Xmlns + "cfdi", EspacioDeNombres),
            new XAttribute(XNamespace.Xmlns + "xsi", Xsi.NamespaceName),
            new XAttribute(Xsi + "schemaLocation", $"{EspacioDeNombres} {Esquema}"),
            new XAttribute("Version", "4.0"),
            new XAttribute("Serie", emision.Serie),
            new XAttribute("Folio", emision.Folio.ToString(CultureInfo.InvariantCulture)),
            new XAttribute("Fecha", emision.Fecha.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture)),
            new XAttribute("FormaPago", factura.FormaPago),
            new XAttribute("SubTotal", Importe(documento.Subtotal)),
            Descuento(documento.Descuento),
            new XAttribute("Moneda", "MXN"),
            new XAttribute("Total", Importe(documento.Total)),
            new XAttribute("TipoDeComprobante", "I"),
            new XAttribute("Exportacion", SinExportacion),
            new XAttribute("MetodoPago", factura.MetodoPago),
            new XAttribute("LugarExpedicion", emision.LugarDeExpedicion),
            InformacionGlobal(factura.Global),
            new XElement(
                Cfdi + "Emisor",
                new XAttribute("Rfc", emisor.Rfc.Valor),
                new XAttribute("Nombre", emisor.Nombre),
                new XAttribute("RegimenFiscal", emisor.RegimenFiscal)),
            new XElement(
                Cfdi + "Receptor",
                new XAttribute("Rfc", receptor.Rfc.Valor),
                new XAttribute("Nombre", receptor.NombreFiscal),
                new XAttribute("DomicilioFiscalReceptor", receptor.CodigoPostal),
                new XAttribute("RegimenFiscalReceptor", receptor.RegimenFiscal),
                new XAttribute("UsoCFDI", factura.UsoCfdi)),
            new XElement(Cfdi + "Conceptos", factura.Partidas.Select(Concepto)),
            Impuestos(documento)));
    }

    /// <summary>RF-FAC-14.</summary>
    private static XElement? InformacionGlobal(PeriodoGlobal? periodo) => periodo is null
        ? null
        : new XElement(
            Cfdi + "InformacionGlobal",
            new XAttribute("Periodicidad", periodo.ClaveDePeriodicidad),
            new XAttribute("Meses", periodo.ClaveDeMes),
            new XAttribute("Año", periodo.Anio.ToString(CultureInfo.InvariantCulture)));

    private static XElement Concepto(PartidaDeFactura partida)
    {
        var (_, traslados, retenciones, _) = partida.Calculada;
        return new XElement(
            Cfdi + "Concepto",
            new XAttribute("ClaveProdServ", partida.ClaveProdServ),
            Opcional("NoIdentificacion", partida.NumeroIdentificacion),
            new XAttribute("Cantidad", partida.Cantidad.ToString("0.######", CultureInfo.InvariantCulture)),
            new XAttribute("ClaveUnidad", partida.ClaveUnidad),
            new XAttribute("Descripcion", partida.Descripcion),
            new XAttribute("ValorUnitario", partida.ValorUnitario.ToString("0.00####", CultureInfo.InvariantCulture)),
            new XAttribute("Importe", Importe(partida.Importe)),
            Descuento(partida.Descuento),
            new XAttribute("ObjetoImp", partida.ObjetoImp),
            // Un nodo vacío no es válido: el que no tiene impuestos no lo lleva.
            Grupo(
                "Impuestos",
                Grupo("Traslados", traslados.Select(t => Impuesto("Traslado", t))),
                Grupo("Retenciones", retenciones.Select(r => Impuesto("Retencion", r)))));
    }

    private static XElement? Impuestos(DocumentoCalculado documento)
    {
        var nodo = Grupo(
            "Impuestos",
            Grupo("Retenciones", documento.Retenciones.Select(r => new XElement(
                Cfdi + "Retencion", new XAttribute("Impuesto", r.Impuesto), new XAttribute("Importe", Importe(r.Importe))))),
            Grupo("Traslados", documento.Traslados.Select(t => Impuesto("Traslado", t))));
        if (documento.Retenciones.Count > 0)
        {
            nodo!.SetAttributeValue("TotalImpuestosRetenidos", Importe(documento.TotalRetenido));
        }

        // Si todo es exento no se trasladó nada, y el total no va.
        if (documento.Traslados.Any(t => t.Importe is not null))
        {
            nodo!.SetAttributeValue("TotalImpuestosTrasladados", Importe(documento.TotalTrasladado));
        }

        return nodo;
    }

    private static XElement Impuesto(string nombre, ImpuestoCalculado impuesto) =>
        new(
            Cfdi + nombre,
            new XAttribute("Base", Importe(impuesto.Base)),
            new XAttribute("Impuesto", impuesto.Impuesto),
            new XAttribute("TipoFactor", impuesto.Factor),
            Opcional("TasaOCuota", impuesto.Tasa?.ToString("0.000000", CultureInfo.InvariantCulture)),
            Opcional("Importe", impuesto.Importe is { } importe ? Importe(importe) : null));

    /// <summary>RF-FAC-12: solo va si hay; el del comprobante es la suma de los de sus conceptos.</summary>
    private static XAttribute? Descuento(decimal descuento) =>
        Opcional("Descuento", descuento == 0m ? null : Importe(descuento));

    private static XElement? Grupo(string nombre, params IEnumerable<XElement?> hijos)
    {
        var presentes = hijos.OfType<XElement>().ToList();
        return presentes.Count == 0 ? null : new XElement(Cfdi + nombre, presentes);
    }

    private static XAttribute? Opcional(string nombre, string? valor) => valor is null ? null : new XAttribute(nombre, valor);

    private static string Importe(decimal importe) => importe.ToString("0.00", CultureInfo.InvariantCulture);
}
