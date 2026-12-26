using System.Security.Cryptography;
using System.Xml;
using System.Xml.Linq;
using Zurqen.Compartido.Dominio;
using Zurqen.Facturacion.Dominio.Cfdi;
using Zurqen.Facturacion.Dominio.Facturas;
using Zurqen.Facturacion.Infraestructura.Cfdi;
using Zurqen.Facturacion.Tests.Soporte;

namespace Zurqen.Facturacion.Tests.Infraestructura;

/// <summary>RF-FAC-02 y D12: la cadena original y el XSD, con los archivos del SAT que van en el programa.</summary>
public sealed class ReglasDelXmlDelSatTests
{
    private static XDocument Sellado()
    {
        var factura = Crear.Emitida(null, Crear.Producto("Laptop  con   cargador"));
        var xml = XmlDelCfdi.Generar(factura, new EmisorDeFactura(Rfc.Crear("ABC010101AB1").Valor, "ABC & CÍA", "601"));
        xml.Root!.SetAttributeValue("NoCertificado", "30001000000500003416");
        xml.Root.SetAttributeValue("Certificado", "Q0VS");
        xml.Root.SetAttributeValue("Sello", "U0VMTE8=");
        return xml;
    }

    [Fact]
    public void La_cadena_original_lleva_los_datos_en_el_orden_del_SAT_sin_el_sello_ni_el_certificado() =>
        Assert.Equal(
            "||4.0|F|12|2026-12-31T23:05:09|03|30001000000500003416|1000.00|MXN|1160.00|I|01|PUE|22000"
            + "|ABC010101AB1|ABC & CÍA|601|XYZ010101AB1|ACEROS DEL NORTE|64000|601|G03"
            + "|43211503|LAP-01|1|H87|Laptop con cargador|1000.00|1000.00|02|1000.00|002|Tasa|0.160000|160.00"
            + "|1000.00|002|Tasa|0.160000|160.00|160.00||",
            ReglasFalsasDelXml.Reales.CadenaOriginal(Sellado()));

    [Fact]
    public void Un_CFDI_bien_hecho_cumple_con_el_XSD_y_revisarlo_no_lo_cambia()
    {
        var xml = Sellado();
        var antes = xml.ToString();

        Assert.Empty(ReglasFalsasDelXml.Reales.Errores(xml));
        Assert.Equal(antes, xml.ToString());
    }

    [Fact]
    public void RF_FAC_14_la_factura_global_cumple_con_el_XSD_y_su_periodo_se_firma()
    {
        var xml = XmlDelCfdi.Generar(
            Crear.GlobalEmitida(("T-1", 100m, IvaDeVenta.Tasa16), ("T-1", 50m, IvaDeVenta.Tasa0), ("T-2", 20m, IvaDeVenta.Exento)), Crear.Emisor);
        xml.Root!.SetAttributeValue("NoCertificado", "30001000000500003416");
        xml.Root.SetAttributeValue("Certificado", "Q0VS");
        xml.Root.SetAttributeValue("Sello", "U0VMTE8=");

        Assert.Empty(ReglasFalsasDelXml.Reales.Errores(xml));
        Assert.Equal(
            "||4.0|F|12|2026-12-31T23:05:09|01|30001000000500003416|156.21|MXN|170.00|I|01|PUE|22000|04|12|2026"
            + "|ABC010101AB1|ABC|601|XAXX010101000|PUBLICO EN GENERAL|22000|616|S01"
            + "|01010101|T-1|1|ACT|Venta|86.21|86.21|02|86.21|002|Tasa|0.160000|13.79"
            + "|01010101|T-1|1|ACT|Venta|50.00|50.00|02|50.00|002|Tasa|0.000000|0.00"
            + "|01010101|T-2|1|ACT|Venta|20.00|20.00|02|20.00|002|Exento"
            + "|86.21|002|Tasa|0.160000|13.79|50.00|002|Tasa|0.000000|0.00|20.00|002|Exento|13.79||",
            ReglasFalsasDelXml.Reales.CadenaOriginal(xml));
    }

    [Theory]
    [InlineData("Moneda", "PESOS")]
    [InlineData("LugarExpedicion", "6400")]
    [InlineData("Total", "1160.0000001")]
    [InlineData("Fecha", "31/12/2026")]
    [InlineData("Sello", null)]
    public void Informa_lo_que_no_cumple(string atributo, string? valor)
    {
        var xml = Sellado();
        xml.Root!.SetAttributeValue(atributo, valor);

        Assert.Contains(ReglasFalsasDelXml.Reales.Errores(xml), e => e.Contains(atributo, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("cfdv40.xsd", "2489B5B535F5CBC6A6C2DB6132620DE1833F85372512D01DEEA62880E700E276")]
    [InlineData("tdCFDI.xsd", "B3B81FE4017B95D5477F23A32F47E8B0571683CFDDFFF1330508C75E02B504CD")]
    [InlineData("catCFDI.xsd", "6C58936CB77576F839A4D7915953CEAF252B9EB9319F9458FE5BB67AE2BB0BB1")]
    [InlineData("cadenaoriginal_4_0.xslt", "B0559B380E73B850CA8A3DA53B077A6051A09D87068D8D98E82DFD4ACFBA7565")]
    [InlineData("utilerias.xslt", "1F7E9C9C04B2239CDF0928E6471D4F48165535C4D4D3EA445EC310B65CDF6C2C")]
    public void Los_archivos_son_los_que_publico_el_SAT(string nombre, string huella)
    {
        using var archivo = (Stream)new ArchivosDelSat()
            .GetEntity(new Uri($"http://www.sat.gob.mx/sitio_internet/cfd/{nombre}"), null, null);

        Assert.Equal(huella, Convert.ToHexString(SHA256.HashData(archivo)));
    }

    [Theory]
    [InlineData("http://www.sat.gob.mx/sitio_internet/cfd/otro.xsd")]
    [InlineData("http://otro.example/sitio_internet/cfd/Pagos/Pagos20.xslt")]
    public void Lo_que_no_va_en_el_programa_no_se_busca_en_la_red(string direccion) =>
        Assert.Equal(
            $"{direccion} no está entre los archivos del SAT que lleva el programa.",
            Assert.Throws<XmlException>(() => new ArchivosDelSat().GetEntity(new Uri(direccion), null, null)).Message);
}
