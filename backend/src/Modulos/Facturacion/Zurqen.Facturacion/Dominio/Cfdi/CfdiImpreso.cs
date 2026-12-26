using System.Globalization;
using System.Xml;
using System.Xml.Linq;
using Zurqen.Facturacion.Dominio.Facturas;

namespace Zurqen.Facturacion.Dominio.Cfdi;

/// <summary>Quien emite o quien recibe.</summary>
/// <param name="CodigoPostal">El del domicilio fiscal; null en el emisor, que en su lugar lleva el de expedición.</param>
public sealed record ParteImpresa(string Rfc, string Nombre, string RegimenFiscal, string? CodigoPostal);

/// <param name="Impuesto">Su clave en <c>c_Impuesto</c>.</param>
/// <param name="Tasa">null si es exento, y en las retenciones de toda la factura, que no la llevan.</param>
/// <param name="Importe">null si es exento.</param>
public sealed record ImpuestoImpreso(string Impuesto, decimal? Tasa, decimal? Importe);

public sealed record ConceptoImpreso(
    string ClaveProdServ,
    string? NumeroIdentificacion,
    decimal Cantidad,
    string ClaveUnidad,
    string Descripcion,
    decimal ValorUnitario,
    decimal Importe,
    decimal Descuento,
    string ObjetoImp,
    IReadOnlyList<ImpuestoImpreso> Traslados,
    IReadOnlyList<ImpuestoImpreso> Retenciones);

public sealed record TimbreImpreso(
    string Uuid, DateTime Fecha, string RfcDelPac, string SelloDelSat, string NumeroDeCertificadoDelSat, string CadenaOriginal);

/// <summary>
/// Lo que se imprime de un CFDI timbrado (RF-FAC-06), leído de su XML: así el PDF nunca dice algo distinto del documento legal,
/// tampoco cuando lo armó el PAC.
/// </summary>
/// <param name="Folio">Con su serie: "F12".</param>
/// <param name="Fecha">La hora del lugar de expedición.</param>
/// <param name="Global">El periodo de una factura global (RF-FAC-14); null en las demás.</param>
/// <param name="Verificacion">La dirección del SAT que va en el código QR.</param>
public sealed record CfdiImpreso(
    string Folio,
    DateTime Fecha,
    string LugarDeExpedicion,
    string Moneda,
    string FormaPago,
    string MetodoPago,
    string UsoCfdi,
    string TipoDeComprobante,
    string Exportacion,
    decimal Subtotal,
    decimal Descuento,
    decimal Total,
    string NumeroDeCertificado,
    string Sello,
    ParteImpresa Emisor,
    ParteImpresa Receptor,
    IReadOnlyList<ConceptoImpreso> Conceptos,
    IReadOnlyList<ImpuestoImpreso> Traslados,
    IReadOnlyList<ImpuestoImpreso> Retenciones,
    TimbreImpreso Timbre,
    string Verificacion,
    PeriodoGlobal? Global = null)
{
    private const string ServicioDeVerificacion = "https://verificacfdi.facturaelectronica.sat.gob.mx/default.aspx";

    private static XNamespace Cfdi => XmlDelCfdi.EspacioDeNombres;

    private static XNamespace Tfd => TimbreFiscal.EspacioDeNombres;

    /// <param name="xml">El CFDI con su timbre, ya comprobado al recibirlo (<see cref="TimbreFiscal"/>).</param>
    public static CfdiImpreso Leer(byte[] xml)
    {
        using var lector = XmlReader.Create(
            new MemoryStream(xml), new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit });
        var c = XDocument.Load(lector).Root!;
        var emisor = Hijo(c, Cfdi + "Emisor");
        var receptor = Hijo(c, Cfdi + "Receptor");
        var timbre = Hijo(Hijo(c, Cfdi + "Complemento"), Tfd + "TimbreFiscalDigital");
        var sello = Texto(c, "Sello");
        return new CfdiImpreso(
            Opcional(c, "Serie") + Opcional(c, "Folio"),
            Momento(c, "Fecha"),
            Texto(c, "LugarExpedicion"),
            Texto(c, "Moneda"),
            Texto(c, "FormaPago"),
            Texto(c, "MetodoPago"),
            Texto(receptor, "UsoCFDI"),
            Texto(c, "TipoDeComprobante"),
            Texto(c, "Exportacion"),
            Numero(c, "SubTotal"),
            NumeroOpcional(c, "Descuento") ?? 0m,
            Numero(c, "Total"),
            Texto(c, "NoCertificado"),
            sello,
            new ParteImpresa(Texto(emisor, "Rfc"), Texto(emisor, "Nombre"), Texto(emisor, "RegimenFiscal"), null),
            new ParteImpresa(
                Texto(receptor, "Rfc"),
                Texto(receptor, "Nombre"),
                Texto(receptor, "RegimenFiscalReceptor"),
                Texto(receptor, "DomicilioFiscalReceptor")),
            [.. Hijo(c, Cfdi + "Conceptos").Elements(Cfdi + "Concepto").Select(Concepto)],
            Impuestos(c, "Traslados", "Traslado"),
            Impuestos(c, "Retenciones", "Retencion"),
            new TimbreImpreso(
                Texto(timbre, "UUID"),
                Momento(timbre, "FechaTimbrado"),
                Texto(timbre, "RfcProvCertif"),
                Texto(timbre, "SelloSAT"),
                Texto(timbre, "NoCertificadoSAT"),
                CadenaOriginal(timbre)),
            Direccion(Texto(timbre, "UUID"), Texto(emisor, "Rfc"), Texto(receptor, "Rfc"), Texto(c, "Total"), sello),
            Periodo(c.Element(Cfdi + "InformacionGlobal")));
    }

    private static PeriodoGlobal? Periodo(XElement? global) => global is null
        ? null
        : PeriodoGlobal.Reconstituir(
            (Periodicidad)Entero(global, "Periodicidad"), Entero(global, "Meses"), Entero(global, "Año"));

    private static ConceptoImpreso Concepto(XElement c) =>
        new(
            Texto(c, "ClaveProdServ"),
            Opcional(c, "NoIdentificacion"),
            Numero(c, "Cantidad"),
            Texto(c, "ClaveUnidad"),
            Texto(c, "Descripcion"),
            Numero(c, "ValorUnitario"),
            Numero(c, "Importe"),
            NumeroOpcional(c, "Descuento") ?? 0m,
            Texto(c, "ObjetoImp"),
            Impuestos(c, "Traslados", "Traslado"),
            Impuestos(c, "Retenciones", "Retencion"));

    /// <summary>Los de una partida o los de toda la factura: los dos cuelgan de su propio nodo Impuestos.</summary>
    private static IReadOnlyList<ImpuestoImpreso> Impuestos(XElement de, string grupo, string nombre) =>
    [
        .. de.Elements(Cfdi + "Impuestos").Elements(Cfdi + grupo).Elements(Cfdi + nombre).Select(i => new ImpuestoImpreso(
            Texto(i, "Impuesto"), NumeroOpcional(i, "TasaOCuota"), NumeroOpcional(i, "Importe"))),
    ];

    /// <summary>
    /// La del complemento de certificación, versión 1.1. Son pocos datos y ninguno se transforma, así que no hace falta el XSLT.
    /// </summary>
    private static string CadenaOriginal(XElement timbre)
    {
        string?[] datos =
        [
            Texto(timbre, "Version"),
            Texto(timbre, "UUID"),
            Texto(timbre, "FechaTimbrado"),
            Texto(timbre, "RfcProvCertif"),
            Opcional(timbre, "Leyenda"),
            Texto(timbre, "SelloCFD"),
            Texto(timbre, "NoCertificadoSAT"),
        ];
        return $"||{string.Join('|', datos.OfType<string>())}||";
    }

    /// <summary>Un RFC puede llevar "&amp;" o "Ñ", y el sello, "+", "/" y "=".</summary>
    private static string Direccion(string uuid, string emisor, string receptor, string total, string sello) =>
        $"{ServicioDeVerificacion}?id={uuid}&re={Uri.EscapeDataString(emisor)}&rr={Uri.EscapeDataString(receptor)}"
        + $"&tt={total}&fe={Uri.EscapeDataString(sello[Math.Max(0, sello.Length - 8)..])}";

    private static XElement Hijo(XElement padre, XName nombre) =>
        padre.Element(nombre) ?? throw new FormatException($"Falta {nombre.LocalName} en el CFDI.");

    private static string Texto(XElement nodo, string atributo) =>
        Opcional(nodo, atributo) ?? throw new FormatException($"Falta {atributo} en {nodo.Name.LocalName}.");

    private static string? Opcional(XElement nodo, string atributo) => nodo.Attribute(atributo)?.Value;

    private static decimal Numero(XElement nodo, string atributo) =>
        decimal.Parse(Texto(nodo, atributo), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture);

    private static int Entero(XElement nodo, string atributo) => int.Parse(Texto(nodo, atributo), CultureInfo.InvariantCulture);

    private static decimal? NumeroOpcional(XElement nodo, string atributo) =>
        Opcional(nodo, atributo) is null ? null : Numero(nodo, atributo);

    private static DateTime Momento(XElement nodo, string atributo) =>
        DateTime.ParseExact(Texto(nodo, atributo), "yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture);
}
