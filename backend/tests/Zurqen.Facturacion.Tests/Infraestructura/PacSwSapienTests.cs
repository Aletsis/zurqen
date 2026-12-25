using System.Net;
using System.Text;
using Microsoft.Extensions.DependencyInjection;
using Zurqen.Facturacion.Aplicacion.Pac;
using Zurqen.Facturacion.Dominio.Cfdi;
using Zurqen.Facturacion.Dominio.Pac;
using Zurqen.Facturacion.Infraestructura.Pac.SwSapien;
using Zurqen.Facturacion.Tests.Soporte;

namespace Zurqen.Facturacion.Tests.Infraestructura;

/// <summary>RF-FAC-03 y RF-FAC-04 con SW Sapien (S3, PR 4b): solo es rechazo lo que SW dice con un código conocido.</summary>
public sealed class PacSwSapienTests
{
    private const string Entrar = "POST https://services.test.sw.com.mx/v2/security/authenticate";
    private const string Alta = "POST https://services.test.sw.com.mx/cfdi33/stamp/v4";
    private const string Consulta = "GET https://api.test.sw.com.mx/management/v2/api/users/balance";
    private const string RutaDeAlta = "/cfdi33/stamp/v4";
    private const string RutaDeEntrada = "/v2/security/authenticate";
    private const string RutaDeSaldo = "/management/v2/api/users/balance";
    private const string NoContesto = "SW Sapien no contestó.";
    private const string Credenciales =
        "SW Sapien no reconoce las credenciales. Genera un token nuevo en su portal o revisa la contraseña.";
    private const string SinTimbres = "La cuenta de SW Sapien se quedó sin timbres.";
    private const string SinConfirmar =
        "SW Sapien no pudo confirmar si timbró esta factura. Búscala en su portal o pregúntale a su soporte.";
    private const string FueraDeRango = "401 - El rango de la fecha de generación no debe de ser mayor a 72 horas para la emisión del timbre.";

    /// <summary>La fecha del CFDI de estas pruebas, leída como si fuera UTC.</summary>
    private static readonly DateTimeOffset Fecha = new(2026, 12, 31, 23, 5, 9, TimeSpan.Zero);

    private readonly SwDeMentira servidor = new();
    private readonly CfdiParaElPac cfdi = new(Sellado(), null);

    private static byte[] Sellado()
    {
        var xml = XmlDelCfdi.Generar(Crear.Emitida(), Crear.Emisor);
        xml.Root!.SetAttributeValue("Sello", "U0VMTE8=");
        return Encoding.UTF8.GetBytes(xml.ToString());
    }

    private static AccesoAlPac ConToken(string token = SwDeMentira.Token) =>
        new(AmbienteDelPac.Pruebas, FormaDeAcceso.Token, null, token);

    private static AccesoAlPac ConContrasena(string contrasena = SwDeMentira.Contrasena) =>
        new(AmbienteDelPac.Pruebas, FormaDeAcceso.UsuarioYContrasena, "ana", contrasena);

    private PacSwSapien Pac(DateTimeOffset? ahora = null) => new(servidor, new RelojFijo(ahora ?? Fecha.AddHours(8)));

    private Task<RespuestaDelPac> Timbrar(AccesoAlPac? acceso = null, DateTimeOffset? ahora = null) =>
        Pac(ahora).TimbrarAsync(cfdi, acceso ?? ConToken(), default);

    private Task<RespuestaDelPac> Buscar(DateTimeOffset? ahora = null) =>
        Pac(ahora ?? Fecha.AddHours(80)).BuscarAsync(cfdi, ConToken(), default);

    private Task<string?> Probar(AccesoAlPac? acceso = null) => Pac().ProbarAsync(acceso ?? ConToken(), Crear.Emisor, default);

    private void Contesta(string ruta, HttpResponseMessage respuesta) => servidor.EnLugar = r => r == ruta ? respuesta : null;

    [Fact]
    public async Task Con_token_manda_el_XML_guardado_sin_cambiarle_nada()
    {
        var timbrado = Assert.IsType<RespuestaDelPac.Timbrado>(await Timbrar());

        Assert.True(TimbreFiscal.Leer(timbrado.Xml, cfdi.Xml).EsExito);
        var pedida = Assert.Single(servidor.Peticiones);
        Assert.Equal(
            ("POST", "https://services.test.sw.com.mx/cfdi33/stamp/v4", "multipart/form-data", "Bearer aaa.bbb.ccc"),
            (pedida.Metodo, pedida.Url, pedida.Tipo, pedida.Acceso));
        Assert.Contains(Encoding.UTF8.GetString(cfdi.Xml), pedida.Cuerpo);
    }

    [Fact]
    public async Task Con_usuario_y_contrasena_primero_pide_un_token()
    {
        Assert.IsType<RespuestaDelPac.Timbrado>(await Timbrar(ConContrasena()));

        Assert.Equal([Entrar, Alta], servidor.Rutas);
        Assert.Equal(("application/json", null), (servidor.Peticiones[0].Tipo, servidor.Peticiones[0].Acceso));
        Assert.Equal("Bearer aaa.bbb.ccc", servidor.Peticiones[1].Acceso);
    }

    [Fact]
    public async Task RF_FAC_04_si_se_pierde_la_respuesta_repetir_el_XML_regresa_el_mismo_timbre()
    {
        servidor.PierdeLaRespuesta = true;

        Assert.Equal(new RespuestaDelPac.SinRespuesta(NoContesto), await Timbrar());
        var segundo = Assert.IsType<RespuestaDelPac.Timbrado>(await Timbrar());
        var tercero = Assert.IsType<RespuestaDelPac.Timbrado>(await Timbrar());

        Assert.True(TimbreFiscal.Leer(segundo.Xml, cfdi.Xml).EsExito);
        Assert.Equal(segundo.Xml, tercero.Xml);
        Assert.Equal(1, servidor.Timbrados);
    }

    [Theory]
    [InlineData("""{"status":"success","data":{"cfdi":""}}""")]
    [InlineData("""{"status":"success"}""")]
    [InlineData("""{"status":"error","message":"307. El comprobante contiene un timbre previo.","data":null}""")]
    [InlineData("""{"status":"error","message":"307 - El comprobante contiene un timbre previo.","data":{"tfd":"<t/>"}}""")]
    public async Task Timbrada_sin_su_XML_no_es_un_rechazo(string cuerpo)
    {
        Contesta(RutaDeAlta, SwDeMentira.Contesta(HttpStatusCode.OK, cuerpo));

        Assert.Equal(new RespuestaDelPac.SinRespuesta("SW Sapien timbró la factura, pero no entregó su XML."), await Timbrar());
    }

    [Theory]
    [InlineData("301")]
    [InlineData("302")]
    [InlineData("303")]
    [InlineData("304")]
    [InlineData("305")]
    [InlineData("306")]
    [InlineData("308")]
    [InlineData("402")]
    [InlineData("CFDI40102")]
    [InlineData("CO1001")]
    [InlineData("CC3001")]
    public async Task Un_codigo_del_comprobante_es_un_rechazo_con_lo_que_dice_SW(string codigo)
    {
        Contesta(RutaDeAlta, SwDeMentira.Error($"{codigo} - Algo está mal.", "En el emisor."));

        Assert.Equal(new RespuestaDelPac.Rechazado(codigo, "Algo está mal. En el emisor."), await Timbrar());
    }

    [Theory]
    [InlineData("El campo DomicilioFiscalReceptor no es el del RFC.", "Revisa el código postal del domicilio fiscal del cliente.")]
    [InlineData("El campo Nombre del receptor no es el del RFC.", "Revisa el nombre fiscal del cliente: va como en su constancia.")]
    [InlineData("La clave de RegimenFiscalReceptor no corresponde.", "Revisa el régimen fiscal del cliente.")]
    [InlineData("UsoCFDI no corresponde con RegimenFiscalReceptor.", "Revisa el uso del CFDI.")]
    public async Task Si_se_conoce_el_dato_por_corregir_se_dice_como_se_llama_en_ZURQEN(string mensaje, string dato)
    {
        // A veces repite el mensaje en el detalle.
        Contesta(RutaDeAlta, SwDeMentira.Error($"CFDI40148 - {mensaje}", mensaje));

        Assert.Equal(new RespuestaDelPac.Rechazado("CFDI40148", $"{mensaje} {dato}"), await Timbrar());
    }

    [Theory]
    [InlineData("AU1000 - Error No Controlado.", "SW Sapien contestó: Error No Controlado.")]
    [InlineData("S1000 - Error No Controlado.", "SW Sapien contestó: Error No Controlado.")]
    [InlineData("CO1000 - Error No Controlado.", "SW Sapien contestó: Error No Controlado.")]
    [InlineData("CFDI3307 - Timbre duplicado.", "SW Sapien contestó: Timbre duplicado.")]
    [InlineData("9301 - Algo nuevo.", "SW Sapien contestó: Algo nuevo.")]
    [InlineData("3011 - Algo nuevo.", "SW Sapien contestó: Algo nuevo.")]
    [InlineData("Algo sin código.", "SW Sapien contestó: Algo sin código.")]
    [InlineData(null, "SW Sapien contestó algo que no se esperaba.")]
    public async Task Lo_que_no_se_conoce_deja_la_factura_en_duda_y_no_rechazada(string? mensaje, string motivo)
    {
        Contesta(RutaDeAlta, SwDeMentira.Error(mensaje));

        Assert.Equal(new RespuestaDelPac.SinRespuesta(motivo), await Timbrar());
    }

    [Theory]
    [InlineData("AU2000 - Inválidos.", Credenciales)]
    [InlineData("AU4000 - No fue posible validar el token.", Credenciales)]
    [InlineData("AU4101 - Viene vacío.", Credenciales)]
    [InlineData("S2102 - Revocado.", Credenciales)]
    [InlineData("El Token debe contener 3 partes", Credenciales)]
    [InlineData("AU2002 - Inactivo.", "La cuenta de SW Sapien está inactiva. Pregúntale a su soporte.")]
    [InlineData("S2101 - Inactivo.", "La cuenta de SW Sapien está inactiva. Pregúntale a su soporte.")]
    [InlineData("AU2001 - Sin saldo.", "La cuenta de SW Sapien se quedó sin timbres.")]
    [InlineData("S2000 - Agotado.", "La cuenta de SW Sapien se quedó sin timbres.")]
    public async Task Un_problema_de_la_cuenta_no_es_de_la_factura(string mensaje, string motivo)
    {
        Contesta(RutaDeAlta, SwDeMentira.Error(mensaje));

        Assert.Equal(new RespuestaDelPac.CuentaConProblema(motivo), await Timbrar());
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError, "SW Sapien contestó algo que no se esperaba (HTTP 500).")]
    [InlineData(HttpStatusCode.TooManyRequests, "SW Sapien contestó algo que no se esperaba (HTTP 429).")]
    [InlineData(HttpStatusCode.OK, NoContesto)]
    [InlineData(HttpStatusCode.BadRequest, NoContesto)]
    public async Task Otra_respuesta_o_una_que_no_es_JSON_no_dice_si_se_timbro(HttpStatusCode codigo, string motivo)
    {
        Contesta(RutaDeAlta, SwDeMentira.Contesta(codigo, "<html>"));

        Assert.Equal(new RespuestaDelPac.SinRespuesta(motivo), await Timbrar());
    }

    [Fact]
    public async Task Una_respuesta_JSON_que_no_es_un_objeto_tampoco()
    {
        Contesta(RutaDeAlta, SwDeMentira.Contesta(HttpStatusCode.OK, "[]"));

        Assert.Equal(new RespuestaDelPac.SinRespuesta("SW Sapien contestó algo que no se esperaba."), await Timbrar());
    }

    [Fact]
    public async Task Un_token_que_no_acepta_es_problema_de_la_cuenta() =>
        Assert.Equal(new RespuestaDelPac.CuentaConProblema(Credenciales), await Timbrar(ConToken("otro")));

    [Theory]
    [InlineData("""{"message":"AU4000 - No fue posible validar el token."}""", Credenciales)]
    [InlineData("""{"message":"AU2001 - Sin saldo."}""", SinTimbres)]
    [InlineData("""{"message":"S2000 - Agotado."}""", SinTimbres)]
    [InlineData("""{"message":"S2101 - Inactivo."}""", "La cuenta de SW Sapien está inactiva. Pregúntale a su soporte.")]
    [InlineData("""{"message":"9301 - Algo nuevo."}""", Credenciales)]
    [InlineData("<html>", Credenciales)]
    [InlineData("", Credenciales)]
    public async Task Con_un_401_se_lee_por_que_antes_de_culpar_a_las_credenciales(string cuerpo, string motivo)
    {
        foreach (var ruta in new[] { RutaDeAlta, RutaDeEntrada, RutaDeSaldo })
        {
            Contesta(ruta, SwDeMentira.Contesta(HttpStatusCode.Unauthorized, cuerpo));

            if (ruta == RutaDeSaldo)
            {
                Assert.Equal(motivo, await Probar());
            }
            else
            {
                Assert.Equal(new RespuestaDelPac.CuentaConProblema(motivo), await Timbrar(ConContrasena()));
            }
        }
    }

    [Fact]
    public async Task Con_la_contrasena_mal_no_se_manda_la_factura()
    {
        Assert.Equal(new RespuestaDelPac.CuentaConProblema(Credenciales), await Timbrar(ConContrasena("otra")));
        Assert.Equal([Entrar], servidor.Rutas);
    }

    [Theory]
    [InlineData(HttpStatusCode.BadRequest, """{"message":"AU1000 - Error No Controlado."}""", "SW Sapien contestó: Error No Controlado.")]
    [InlineData(HttpStatusCode.OK, """{"status":"success","data":{"token":null}}""", "SW Sapien contestó algo que no se esperaba.")]
    [InlineData(HttpStatusCode.BadGateway, "", "SW Sapien contestó algo que no se esperaba (HTTP 502).")]
    public async Task Si_no_puede_entrar_por_una_falla_de_SW_se_intenta_despues(HttpStatusCode codigo, string cuerpo, string motivo)
    {
        Contesta(RutaDeEntrada, SwDeMentira.Contesta(codigo, cuerpo));

        Assert.Equal(new RespuestaDelPac.SinRespuesta(motivo), await Timbrar(ConContrasena()));
        Assert.Equal([Entrar], servidor.Rutas);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(59)]
    public async Task Una_fecha_fuera_de_rango_en_una_factura_reciente_es_un_rechazo(int horas)
    {
        Contesta(RutaDeAlta, SwDeMentira.Error(FueraDeRango));

        Assert.Equal(
            "401", Assert.IsType<RespuestaDelPac.Rechazado>(await Timbrar(ahora: Fecha.AddHours(horas))).Codigo);
    }

    [Theory]
    [InlineData(60)]
    [InlineData(80)]
    public async Task Cerca_de_las_72_horas_una_fecha_fuera_de_rango_no_dice_si_ya_se_habia_timbrado(int horas)
    {
        Contesta(RutaDeAlta, SwDeMentira.Error(FueraDeRango));

        Assert.Equal(new RespuestaDelPac.SinRespuesta(SinConfirmar), await Timbrar(ahora: Fecha.AddHours(horas)));
    }

    [Fact]
    public async Task Buscar_una_vencida_que_si_timbro_regresa_su_timbre()
    {
        var timbrado = Assert.IsType<RespuestaDelPac.Timbrado>(await Timbrar());

        Assert.Equal(timbrado.Xml, Assert.IsType<RespuestaDelPac.Timbrado>(await Buscar()).Xml);
        Assert.Equal(1, servidor.Timbrados);
    }

    [Theory]
    [InlineData(FueraDeRango)]
    [InlineData("304 - El CSD del Emisor ha sido revocado.")]
    public async Task Buscar_nunca_da_por_no_timbrada_a_una_vencida(string mensaje)
    {
        Contesta(RutaDeAlta, SwDeMentira.Error(mensaje));

        Assert.Equal(new RespuestaDelPac.SinRespuesta(SinConfirmar), await Buscar());
    }

    [Fact]
    public async Task Buscar_dice_si_el_problema_es_de_la_cuenta()
    {
        Contesta(RutaDeAlta, SwDeMentira.Error("S2000 - Agotado."));

        Assert.Equal(new RespuestaDelPac.CuentaConProblema("La cuenta de SW Sapien se quedó sin timbres."), await Buscar());
    }

    [Fact]
    public async Task Probar_consulta_el_saldo_y_no_timbra()
    {
        Assert.Null(await Probar());
        Assert.Null(await Probar(ConContrasena()));

        Assert.Equal([Consulta, Entrar, Consulta], servidor.Rutas);
        Assert.All(servidor.Peticiones.Where(p => p.Metodo == "GET"), p => Assert.Equal("Bearer aaa.bbb.ccc", p.Acceso));
    }

    [Fact]
    public async Task Probar_dice_por_que_no_sirve_la_cuenta()
    {
        Assert.Equal(Credenciales, await Probar(ConToken("otro")));
        Assert.Equal(Credenciales, await Probar(ConContrasena("otra")));
        servidor.Saldo = new { stampsBalance = 0, isUnlimited = false };
        Assert.Equal("La cuenta de SW Sapien no tiene timbres.", await Probar());
        servidor.Saldo = new { stampsBalance = 0, isUnlimited = true };
        Assert.Null(await Probar());
        servidor.Saldo = null;
        Assert.Equal(NoContesto, await Probar());
        Contesta(RutaDeEntrada, SwDeMentira.Contesta(HttpStatusCode.BadGateway));
        Assert.Equal("SW Sapien contestó algo que no se esperaba (HTTP 502).", await Probar(ConContrasena()));
        Contesta(RutaDeSaldo, SwDeMentira.Contesta(HttpStatusCode.NotFound));
        Assert.Equal("SW Sapien contestó algo que no se esperaba (HTTP 404).", await Probar());
        servidor.EnLugar = _ => throw new HttpRequestException("Sin red.");
        Assert.Equal(NoContesto, await Probar());
    }

    [Fact]
    public async Task Si_se_apaga_el_Worker_la_cancelacion_no_se_confunde_con_una_falla_de_red()
    {
        using var apagado = new CancellationTokenSource();
        await apagado.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Pac().TimbrarAsync(cfdi, ConToken(), apagado.Token));
    }

    [Fact]
    public void Se_ofrece_solo_en_pruebas_mientras_no_se_compruebe_con_una_cuenta_real()
    {
        var servicios = new ServiceCollection();
        servicios.AddSingleton(TimeProvider.System);
        servicios.AgregarSwSapien();
        using var armados = servicios.BuildServiceProvider();

        var pac = Assert.IsType<PacSwSapien>(armados.GetRequiredService<IProveedorTimbrado>());

        Assert.Equal(("SwSapien", "SW Sapien"), (pac.Clave, pac.Nombre));
        Assert.Equal([AmbienteDelPac.Pruebas], pac.Ambientes);
        Assert.Equal([FormaDeAcceso.Token, FormaDeAcceso.UsuarioYContrasena], pac.FormasDeAcceso);
    }
}
