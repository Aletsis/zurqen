using System.Xml.Linq;
using Zurqen.Comercial.Contratos.Clientes;
using Zurqen.Comercial.Contratos.Productos;
using Zurqen.Compartido.Dominio;
using Zurqen.Facturacion.Dominio.Cfdi;
using Zurqen.Facturacion.Dominio.Facturas;
using Zurqen.Facturacion.Tests.Soporte;

namespace Zurqen.Facturacion.Tests.Dominio;

/// <summary>RF-FAC-02: el XML que sale de cada factura, y que el XSD del SAT lo admite.</summary>
public sealed class XmlDelCfdiTests
{
    private static readonly XNamespace Cfdi = "http://www.sat.gob.mx/cfd/4";

    private static XElement Generar(params ProductoDeEmpresa[] productos) => Generar(Crear.Emitida(null, productos));

    private static XElement Generar(Factura factura)
    {
        var xml = XmlDelCfdi.Generar(factura, new EmisorDeFactura(Rfc.Crear("ABC010101AB1").Valor, "ABC & CÍA", "601"));

        // Con un sello con la forma correcta, todo lo demás debe cumplir el XSD.
        var sellado = new XDocument(xml);
        sellado.Root!.SetAttributeValue("NoCertificado", "30001000000500003416");
        sellado.Root.SetAttributeValue("Certificado", "Q0VS");
        sellado.Root.SetAttributeValue("Sello", "U0VMTE8=");
        Assert.Empty(ReglasFalsasDelXml.Reales.Errores(sellado));
        return xml.Root!;
    }

    private static string Atributos(XElement e) =>
        string.Join(" ", e.Attributes().Where(a => a.Name.Namespace == XNamespace.None).Select(a => $"{a.Name}={a.Value}"));

    private static IEnumerable<string> Hijos(XElement? e) => e!.Elements().Select(h => $"{h.Name.LocalName} {Atributos(h)}".Trim());

    [Fact]
    public void Lleva_los_datos_de_la_factura_y_del_emisor()
    {
        var xml = Generar();

        Assert.Equal(
            "Version=4.0 Serie=F Folio=12 Fecha=2026-12-31T23:05:09 FormaPago=03 SubTotal=1000.00 Moneda=MXN Total=1160.00 "
            + "TipoDeComprobante=I Exportacion=01 MetodoPago=PUE LugarExpedicion=22000",
            Atributos(xml));
        Assert.Equal(
            "http://www.sat.gob.mx/cfd/4 http://www.sat.gob.mx/sitio_internet/cfd/4/cfdv40.xsd",
            xml.Attribute(XName.Get("schemaLocation", "http://www.w3.org/2001/XMLSchema-instance"))!.Value);
        Assert.Equal("cfdi", xml.GetPrefixOfNamespace(Cfdi));
        Assert.Equal(["Emisor", "Receptor", "Conceptos", "Impuestos"], xml.Elements().Select(e => e.Name.LocalName));
        Assert.Equal("Rfc=ABC010101AB1 Nombre=ABC & CÍA RegimenFiscal=601", Atributos(xml.Element(Cfdi + "Emisor")!));
        Assert.Equal(
            "Rfc=XYZ010101AB1 Nombre=ACEROS DEL NORTE DomicilioFiscalReceptor=64000 RegimenFiscalReceptor=601 UsoCFDI=G03",
            Atributos(xml.Element(Cfdi + "Receptor")!));
    }

    [Fact]
    public void RF_FAC_12_los_descuentos_van_en_cada_concepto_y_los_impuestos_sobre_lo_que_queda()
    {
        var xml = Generar(Crear.EmitidaConDescuentos());

        Assert.Equal(
            ("1100.00", "150.00", "1086.80"),
            (xml.Attribute("SubTotal")!.Value, xml.Attribute("Descuento")!.Value, xml.Attribute("Total")!.Value));
        var conceptos = xml.Descendants(Cfdi + "Concepto").ToList();
        Assert.Equal(["1000.00", "100.00"], conceptos.Select(c => c.Attribute("Importe")!.Value));
        Assert.Equal(["145.00", "5.00"], conceptos.Select(c => c.Attribute("Descuento")!.Value));
        Assert.Equal(
            ["Traslado Base=855.00 Impuesto=002 TipoFactor=Tasa TasaOCuota=0.160000 Importe=136.80"],
            Hijos(conceptos[0].Element(Cfdi + "Impuestos")!.Element(Cfdi + "Traslados")));
    }

    [Fact]
    public void Cada_partida_lleva_sus_impuestos_y_el_documento_su_resumen()
    {
        var xml = Generar(
            Crear.Producto("Honorarios", 1234.567891m, Crear.Iva16, Crear.RetencionDeIsr, Crear.RetencionDeIva),
            Crear.Producto("Laptop", 100m));

        var concepto = xml.Descendants(Cfdi + "Concepto").First();
        Assert.Equal(
            "ClaveProdServ=43211503 NoIdentificacion=LAP-01 Cantidad=1 ClaveUnidad=H87 Descripcion=Honorarios "
            + "ValorUnitario=1234.567891 Importe=1234.57 ObjetoImp=02",
            Atributos(concepto));
        var impuestos = concepto.Element(Cfdi + "Impuestos")!;
        Assert.Equal(["Traslados", "Retenciones"], Hijos(impuestos));
        Assert.Equal(
            ["Traslado Base=1234.57 Impuesto=002 TipoFactor=Tasa TasaOCuota=0.160000 Importe=197.53"],
            Hijos(impuestos.Element(Cfdi + "Traslados")));
        Assert.Equal(
            [
                "Retencion Base=1234.57 Impuesto=001 TipoFactor=Tasa TasaOCuota=0.012500 Importe=15.43",
                "Retencion Base=1234.57 Impuesto=002 TipoFactor=Tasa TasaOCuota=0.106667 Importe=131.69",
            ],
            Hijos(impuestos.Element(Cfdi + "Retenciones")));

        // En el resumen el orden es el contrario, y lo retenido no se separa por tasa.
        var resumen = xml.Element(Cfdi + "Impuestos")!;
        Assert.Equal("TotalImpuestosRetenidos=147.12 TotalImpuestosTrasladados=213.53", Atributos(resumen));
        Assert.Equal(["Retenciones", "Traslados"], Hijos(resumen));
        Assert.Equal(
            ["Retencion Impuesto=001 Importe=15.43", "Retencion Impuesto=002 Importe=131.69"],
            Hijos(resumen.Element(Cfdi + "Retenciones")));
        Assert.Equal(
            ["Traslado Base=1334.57 Impuesto=002 TipoFactor=Tasa TasaOCuota=0.160000 Importe=213.53"],
            Hijos(resumen.Element(Cfdi + "Traslados")));
    }

    [Fact]
    public void Si_todo_es_exento_no_hay_total_trasladado()
    {
        var xml = Generar(Crear.Producto("Libro", 100m, Crear.IvaExento));

        var resumen = xml.Element(Cfdi + "Impuestos")!;
        Assert.Equal(string.Empty, Atributos(resumen));
        Assert.Equal(["Traslados"], Hijos(resumen));
        Assert.Equal(["Traslado Base=100.00 Impuesto=002 TipoFactor=Exento"], Hijos(resumen.Element(Cfdi + "Traslados")));
        Assert.Equal(["Traslado Base=100.00 Impuesto=002 TipoFactor=Exento"], Hijos(xml.Descendants(Cfdi + "Traslados").First()));
    }

    [Fact]
    public void Lo_que_no_es_objeto_de_impuesto_no_lleva_el_nodo_ni_el_numero_que_no_tiene()
    {
        var xml = Generar(Crear.Producto("Donativo", 50m) with { ObjetoImp = "01", Impuestos = [], NumeroIdentificacion = null });

        Assert.Empty(xml.Descendants(Cfdi + "Impuestos"));
        Assert.Null(xml.Descendants(Cfdi + "Concepto").Single().Attribute("NoIdentificacion"));
        Assert.Equal("50.00", xml.Attribute("Total")!.Value);
    }

    [Fact]
    public void Un_borrador_o_un_cliente_sin_datos_fiscales_no_tienen_XML()
    {
        var emisor = new EmisorDeFactura(Rfc.Crear("ABC010101AB1").Valor, "ABC", "601");

        Assert.StartsWith(
            "La factura todavía no se emite.",
            Assert.Throws<ArgumentException>(() => XmlDelCfdi.Generar(Crear.Factura(), emisor)).Message);
        Assert.StartsWith(
            "El cliente no tiene datos fiscales.",
            Assert.Throws<ArgumentException>(() => XmlDelCfdi.Generar(
                Crear.Emitida(new ClienteDeEmpresa(Guid.CreateVersion7(), "Prospecto", null, null, true)), emisor)).Message);
    }
}
