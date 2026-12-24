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
        { Timbrado().Replace("SelloCFD=\"AA==\"", "SelloCFD=\"ZZ==\""), "El PAC regresó un CFDI distinto del que se le mandó." },
        { "no es xml", "El PAC regresó un CFDI que no se puede leer." },
        { Timbrado().Replace("0F0E0D0C", "zz"), "El PAC regresó un CFDI que no se puede leer." },
        { Timbrado().Replace("2027-01-05T10:11:12", "ayer"), "El PAC regresó un CFDI que no se puede leer." },
        { Timbrado().Replace("SelloSAT=\"QkI=\"", ""), "El PAC regresó un CFDI que no se puede leer." },
    };

    [Theory]
    [MemberData(nameof(Malos))]
    public void No_acepta_otro_CFDI_ni_uno_sin_timbre(string recibido, string motivo) =>
        Assert.Equal(motivo, Assert.IsType<ErrorDeRegla>(Leer(recibido).Error).Mensaje);
}
