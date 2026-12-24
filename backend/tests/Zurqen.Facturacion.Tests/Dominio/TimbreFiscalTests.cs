using System.Text;
using Zurqen.Compartido.Dominio;
using Zurqen.Facturacion.Dominio.Cfdi;

namespace Zurqen.Facturacion.Tests.Dominio;

/// <summary>RF-FAC-03: solo se acepta el timbre del mismo CFDI que se mandó.</summary>
public sealed class TimbreFiscalTests
{
    private const string Enviado =
        """<c:Comprobante xmlns:c="http://www.sat.gob.mx/cfd/4" Sello="AA==" Total="1.00"><c:Emisor Rfc="ABC010101AB1"/></c:Comprobante>""";

    private const string Timbre =
        """<t:TimbreFiscalDigital xmlns:t="http://www.sat.gob.mx/TimbreFiscalDigital" Version="1.1" UUID="0F0E0D0C-0B0A-0908-0706-050403020100" FechaTimbrado="2027-01-05T10:11:12" RfcProvCertif="SPR190613I52" SelloCFD="AA==" NoCertificadoSAT="30001000000500003456" SelloSAT="QkI="/>""";

    private static string Timbrado(string timbre = Timbre) =>
        Enviado.Replace("</c:Comprobante>", $"<c:Complemento>{timbre}</c:Complemento></c:Comprobante>");

    private static Resultado<TimbreFiscal> Leer(string recibido) =>
        TimbreFiscal.Leer(Encoding.UTF8.GetBytes(recibido), Encoding.UTF8.GetBytes(Enviado));

    [Fact]
    public void Lee_el_timbre_y_conserva_el_XML_como_llego()
    {
        // El PAC puede acomodar los espacios entre nodos de otra forma.
        var recibido = Timbrado().Replace("><", ">\n  <");

        var timbre = Leer(recibido).Valor;

        Assert.Equal(Guid.Parse("0f0e0d0c-0b0a-0908-0706-050403020100"), timbre.Uuid);
        Assert.Equal(new DateTime(2027, 1, 5, 10, 11, 12), timbre.Fecha);
        Assert.Equal(
            ("SPR190613I52", "QkI=", "30001000000500003456"),
            (timbre.RfcDelPac, timbre.SelloDelSat, timbre.NumeroDeCertificadoDelSat));
        Assert.Equal(recibido, Encoding.UTF8.GetString(timbre.Xml));
    }

    public static TheoryData<string, string> Malos => new()
    {
        { Enviado, "El PAC regresó un CFDI sin timbre." },
        { Timbrado(""), "El PAC regresó un CFDI sin timbre." },
        { Timbrado().Replace("1.00", "2.00"), "El PAC regresó un CFDI distinto del que se le mandó." },
        { Timbrado().Replace("SelloCFD=\"AA==\"", "SelloCFD=\"ZZ==\""), "El PAC regresó un timbre que no es de ese CFDI." },
        { "no es xml", "El PAC regresó un CFDI que no se puede leer." },
        { Timbrado().Replace("0F0E0D0C", "zz"), "El PAC regresó un CFDI que no se puede leer." },
        { Timbrado().Replace("2027-01-05T10:11:12", "ayer"), "El PAC regresó un CFDI que no se puede leer." },
        { Timbrado().Replace("SelloSAT=\"QkI=\"", ""), "El PAC regresó un CFDI que no se puede leer." },
    };

    [Theory]
    [MemberData(nameof(Malos))]
    public void No_acepta_otro_CFDI_ni_uno_sin_timbre(string recibido, string motivo) =>
        Assert.Equal(motivo, Assert.IsType<ErrorDeRegla>(Leer(recibido).Error).Mensaje);

    private const string Esperado =
        """
        <c:Comprobante xmlns:c="http://www.sat.gob.mx/cfd/4" Serie="F" Folio="12" Fecha="2026-12-31T23:05:09" LugarExpedicion="22000" FormaPago="03" MetodoPago="PUE" Moneda="MXN" SubTotal="100.00" Total="116.00" TipoDeComprobante="I">
          <c:Emisor Rfc="ABC010101AB1"/><c:Receptor Rfc="XYZ010101AB1" UsoCFDI="G03"/>
          <c:Conceptos><c:Concepto ClaveProdServ="43211503" Cantidad="2" ClaveUnidad="H87" Descripcion="Laptop  roja" ValorUnitario="50.00" Importe="100.00" ObjetoImp="02">
            <c:Impuestos><c:Traslados><c:Traslado Base="100.00" Impuesto="002" TipoFactor="Tasa" TasaOCuota="0.160000" Importe="16.00"/></c:Traslados></c:Impuestos>
          </c:Concepto></c:Conceptos>
          <c:Impuestos TotalImpuestosTrasladados="16.00"><c:Traslados><c:Traslado Base="100.00" Impuesto="002" TipoFactor="Tasa" TasaOCuota="0.160000" Importe="16.00"/></c:Traslados></c:Impuestos>
        </c:Comprobante>
        """;

    private static Resultado<TimbreFiscal> LeerSellado(Func<string, string> cambio) =>
        TimbreFiscal.LeerSelladoPorElPac(
            Encoding.UTF8.GetBytes(cambio(Esperado)
                .Replace("Serie=\"F\"", "Sello=\"AA==\" Serie=\"F\"")
                .Replace("</c:Comprobante>", $"<c:Complemento>{Timbre}</c:Complemento></c:Comprobante>")),
            Encoding.UTF8.GetBytes(Esperado));

    [Fact]
    public void El_que_sella_el_PAC_puede_escribir_lo_mismo_de_otra_forma()
    {
        var timbre = LeerSellado(xml => xml
            .Replace("116.00", "116").Replace("50.00", "50.000000").Replace("0.160000", "0.16").Replace("Laptop  roja", "Laptop roja")
            .Replace("ClaveUnidad", "Descuento=\"0.00\" Unidad=\"Pieza\" ClaveUnidad").Replace("Moneda", "NoCertificado=\"1\" Moneda"));

        Assert.Equal(Guid.Parse("0f0e0d0c-0b0a-0908-0706-050403020100"), timbre.Valor.Uuid);
    }

    [Theory]
    [InlineData("TipoDeComprobante=\"I\"", "TipoDeComprobante=\"E\"", "tipo de comprobante")]
    [InlineData("Folio=\"12\"", "Folio=\"13\"", "folio")]
    [InlineData("Serie=\"F\"", "Sello=\"AA==\" Serie=\"G\"", "folio")]
    [InlineData("23:05:09", "22:05:09", "fecha")]
    [InlineData("22000", "64000", "lugar de expedición")]
    [InlineData("ABC010101AB1", "EKU9003173C9", "RFC de la empresa")]
    [InlineData("XYZ010101AB1", "EKU9003173C9", "RFC del cliente")]
    [InlineData("G03", "G01", "uso del CFDI")]
    [InlineData("FormaPago=\"03\"", "FormaPago=\"01\"", "forma y método de pago")]
    [InlineData("PUE", "PPD", "forma y método de pago")]
    [InlineData("MXN", "USD", "moneda")]
    [InlineData("43211503", "43211504", "partidas")]
    [InlineData("Cantidad=\"2\"", "Cantidad=\"3\"", "partidas")]
    [InlineData("H87", "E48", "partidas")]
    [InlineData("roja", "azul", "partidas")]
    [InlineData("ValorUnitario=\"50.00\"", "ValorUnitario=\"51.00\"", "partidas")]
    [InlineData(" Importe=\"100.00\"", " Importe=\"99.99\"", "partidas")]
    [InlineData("ObjetoImp=\"02\"", "ObjetoImp=\"03\"", "partidas")]
    [InlineData("ClaveUnidad", "NoIdentificacion=\"1\" ClaveUnidad", "partidas")]
    [InlineData("ClaveUnidad", "Descuento=\"1\" ClaveUnidad", "partidas")]
    [InlineData("Base=\"100.00\"", "Base=\"99.00\"", "partidas, impuestos")]
    [InlineData("Impuesto=\"002\"", "Impuesto=\"003\"", "partidas, impuestos")]
    [InlineData("TipoFactor=\"Tasa\"", "TipoFactor=\"Cuota\"", "partidas, impuestos")]
    [InlineData("0.160000", "0.080000", "partidas, impuestos")]
    [InlineData("Importe=\"16.00\"", "Importe=\"16.01\"", "partidas, impuestos")]
    [InlineData("SubTotal=\"100.00\"", "SubTotal=\"100.01\"", "subtotal")]
    [InlineData("SubTotal", "Descuento=\"1\" SubTotal", "descuento")]
    [InlineData("Total=\"116.00\"", "Total=\"116.01\"", "total")]
    public void El_que_sella_el_PAC_tiene_que_decir_lo_mismo(string antes, string despues, string donde) =>
        Assert.Equal(
            $"El CFDI que timbró el PAC no coincide con la factura en: {donde}.",
            Assert.IsType<ErrorDeRegla>(LeerSellado(xml => xml.Replace(antes, despues)).Error).Mensaje);
}
