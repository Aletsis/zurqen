using Zurqen.Facturacion.Aplicacion.Pac;
using Zurqen.Facturacion.Dominio.Cfdi;
using Zurqen.Facturacion.Dominio.Pac;
using Zurqen.Facturacion.Infraestructura.Pac;
using Zurqen.Facturacion.Tests.Soporte;

namespace Zurqen.Facturacion.Tests.Infraestructura;

/// <summary>S3, PR 4a: el PAC de mentira se porta como uno de verdad, y como se le pida.</summary>
public sealed class PacSimuladoTests
{
    private readonly PacSimulado pac = new(new RelojFijo(new DateTimeOffset(2027, 1, 1, 3, 4, 5, TimeSpan.Zero)));
    private readonly byte[] xml = [.. """<?xml version="1.0"?><c:Comprobante xmlns:c="http://www.sat.gob.mx/cfd/4" Sello="AA=="><c:Emisor/></c:Comprobante>"""u8];

    private static AccesoAlPac Con(string secreto) => new(AmbienteDelPac.Pruebas, FormaDeAcceso.Token, null, secreto);

    private Task<RespuestaDelPac> Timbrar(string secreto) => pac.TimbrarAsync(new CfdiParaElPac(xml, null), Con(secreto), default);

    private Task<RespuestaDelPac> Buscar(string secreto = "x") => pac.BuscarAsync(new CfdiParaElPac(xml, null), Con(secreto), default);

    [Fact]
    public async Task Timbra_y_al_repetir_regresa_el_mismo_timbre()
    {
        Assert.IsType<RespuestaDelPac.NoEncontrado>(await Buscar());

        var primera = Assert.IsType<RespuestaDelPac.Timbrado>(await Timbrar("x"));
        // Aunque ahora la cuenta tenga otro problema: ya estaba timbrado.
        var segunda = Assert.IsType<RespuestaDelPac.Timbrado>(await Timbrar(PacSimulado.Rechaza));

        Assert.Same(primera.Xml, segunda.Xml);
        Assert.Same(primera.Xml, Assert.IsType<RespuestaDelPac.Timbrado>(await Buscar()).Xml);
        var timbre = TimbreFiscal.Leer(primera.Xml, xml).Valor;
        Assert.Equal(new DateTime(2026, 12, 31, 21, 4, 5), timbre.Fecha);
        Assert.Equal(
            ("AAA010101AAA", "U0lNVUxBRE8=", "00000000000000000000"),
            (timbre.RfcDelPac, timbre.SelloDelSat, timbre.NumeroDeCertificadoDelSat));
        // Otro proceso le daría el mismo UUID.
        var enOtro = await new PacSimulado(TimeProvider.System).TimbrarAsync(new CfdiParaElPac(xml, null), Con("x"), default);
        Assert.Equal(timbre.Uuid, TimbreFiscal.Leer(Assert.IsType<RespuestaDelPac.Timbrado>(enOtro).Xml, xml).Valor.Uuid);
    }

    [Fact]
    public async Task Cuando_se_pierde_la_respuesta_ya_estaba_timbrado()
    {
        Assert.Equal(
            new RespuestaDelPac.SinRespuesta("El PAC simulado timbró, pero se perdió su respuesta."),
            await Timbrar(PacSimulado.PierdeLaRespuesta));

        Assert.IsType<RespuestaDelPac.Timbrado>(await Buscar());
        Assert.IsType<RespuestaDelPac.Timbrado>(await Timbrar(PacSimulado.PierdeLaRespuesta));
    }

    [Fact]
    public async Task Rechaza_no_contesta_o_acusa_un_problema_de_la_cuenta_sin_timbrar()
    {
        var sinTimbres = new RespuestaDelPac.CuentaConProblema("La cuenta del PAC se quedó sin timbres.");
        var malas = new RespuestaDelPac.CuentaConProblema("El PAC no reconoce las credenciales de la empresa.");
        var nada = new RespuestaDelPac.SinRespuesta("El PAC simulado no contestó.");

        Assert.Equal(
            new RespuestaDelPac.Rechazado(
                "CFDI40148", "El código postal del receptor no coincide con el que tiene registrado el SAT."),
            await Timbrar(PacSimulado.Rechaza));
        Assert.Equal(nada, await Timbrar(PacSimulado.NoContesta));
        Assert.Equal(nada, await Buscar(PacSimulado.NoContesta));
        Assert.Equal(sinTimbres, await Timbrar(PacSimulado.SinTimbres));
        Assert.Equal(sinTimbres, await Buscar(PacSimulado.SinTimbres));
        Assert.Equal(malas, await Timbrar(PacSimulado.CredencialesMalas));
        Assert.IsType<RespuestaDelPac.NoEncontrado>(await Buscar());
    }

    [Theory]
    [InlineData("x", null)]
    [InlineData(PacSimulado.NoContesta, "El PAC simulado no contestó.")]
    [InlineData(PacSimulado.SinTimbres, "La cuenta del PAC se quedó sin timbres.")]
    [InlineData(PacSimulado.CredencialesMalas, "El PAC no reconoce las credenciales de la empresa.")]
    public async Task Probar_la_conexion_dice_si_las_credenciales_sirven(string secreto, string? problema) =>
        Assert.Equal(problema, await pac.ProbarAsync(Con(secreto), Crear.Emisor, default));

    [Fact]
    public void Solo_ofrece_pruebas_y_los_dos_accesos()
    {
        Assert.Equal(("Simulado", "PAC simulado"), (pac.Clave, pac.Nombre));
        Assert.Equal([AmbienteDelPac.Pruebas], pac.Ambientes);
        Assert.Equal([FormaDeAcceso.UsuarioYContrasena, FormaDeAcceso.Token], pac.FormasDeAcceso);
    }
}
