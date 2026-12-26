using System.Net;
using System.Text;
using System.Text.Json;
using System.Xml.Linq;
using Microsoft.Extensions.DependencyInjection;
using Zurqen.Facturacion.Aplicacion.Pac;
using Zurqen.Facturacion.Dominio.Cfdi;
using Zurqen.Facturacion.Dominio.Facturas;
using Zurqen.Facturacion.Dominio.Pac;
using Zurqen.Facturacion.Infraestructura.Pac.Facturama;
using Zurqen.Facturacion.Tests.Soporte;
using static Zurqen.Facturacion.Tests.Soporte.FacturamaDeMentira;

namespace Zurqen.Facturacion.Tests.Infraestructura;

/// <summary>RF-FAC-03 y RF-FAC-04 con Facturama (S3, PR 4c): nunca se manda lo que ya podría estar timbrado.</summary>
public sealed class PacFacturamaTests
{
    private const string Alta = "POST /3/cfdis";
    private const string Listado = "GET /cfdi";
    private const string Perfil = "GET /taxentity";
    private const string Sucursales = "GET /api/BranchOffice";
    private const string Series = "GET /api/serie/s1";
    private const string AltaDeSerie = "POST /api/serie/s1";

    private readonly FacturamaDeMentira servidor = new();
    private readonly PacFacturama pac;
    private readonly CfdiParaElPac cfdi;

    public PacFacturamaTests()
    {
        pac = new PacFacturama(servidor);
        cfdi = De(Crear.Emitida());
    }

    private CfdiParaElPac De(Factura factura)
    {
        var xml = XmlDelCfdi.Generar(factura, Crear.Emisor);
        return servidor.Esperado = new CfdiParaElPac(Encoding.UTF8.GetBytes(xml.ToString()), pac.Solicitud(xml));
    }

    private static AccesoAlPac Acceso(AmbienteDelPac ambiente = AmbienteDelPac.Pruebas) =>
        new(ambiente, FormaDeAcceso.UsuarioYContrasena, "ana", "contraseña");

    private Task<RespuestaDelPac> Timbrar() => pac.TimbrarAsync(cfdi, Acceso(), default);

    private Task<RespuestaDelPac> Buscar() => pac.BuscarAsync(cfdi, Acceso(), default);

    private int Altas => servidor.Rutas.Count(r => r == Alta);

    private void Contesta(string ruta, HttpStatusCode codigo, string cuerpo = "") =>
        servidor.EnLugar = (r, _) => r == ruta ? FacturamaDeMentira.Contesta(codigo, cuerpo) : null;

    /// <summary>Una que ya está en la cuenta con el folio F12; por omisión, igual a la nuestra.</summary>
    private void YaHay(
        string rfc = "XYZ010101AB1", object? total = null, string fecha = "2026-12-31T23:05:09", string? uuid = "u", string estado = "active",
        string serie = "F", object? folio = null) =>
        servidor.Facturas.Add(new()
        {
            ["Id"] = "ya",
            ["Serie"] = serie,
            ["Folio"] = folio ?? "12",
            ["Rfc"] = rfc,
            ["Total"] = total ?? 1160.0m,
            ["Date"] = fecha,
            ["Uuid"] = uuid,
            ["Status"] = estado,
        });

    [Fact]
    public async Task Revisa_la_cuenta_busca_manda_lo_guardado_y_baja_el_XML()
    {
        var timbrado = Assert.IsType<RespuestaDelPac.Timbrado>(await Timbrar());

        Assert.Equal([Perfil, Listado, Sucursales, Series, Alta, "GET /cfdi/xml/issued/id-1"], servidor.Rutas);
        Assert.Equal(servidor.Xmls["id-1"], timbrado.Xml);
        Assert.True(TimbreFiscal.LeerSelladoPorElPac(timbrado.Xml, cfdi.Xml).EsExito);
        Assert.Equal(Encoding.UTF8.GetString(cfdi.Solicitud!), servidor.Peticiones[4].Cuerpo);
        Assert.Equal(
            "https://apisandbox.facturama.mx/cfdi?type=issued&status=all&serie=F&folioStart=12&folioEnd=12&page=0",
            servidor.Peticiones[1].Url);
        var basica = "Basic " + Convert.ToBase64String(Encoding.UTF8.GetBytes("ana:contraseña"));
        Assert.All(servidor.Peticiones, p => Assert.Equal(basica, p.Acceso));
    }

    [Fact]
    public async Task La_serie_que_falta_se_agrega_en_la_sucursal_del_codigo_postal()
    {
        servidor.Sucursales[1].Series.Clear();
        servidor.Sucursales.Add(("22000", ["G"]));

        Assert.IsType<RespuestaDelPac.Timbrado>(await Timbrar());

        Assert.Equal(
            [Perfil, Listado, Sucursales, Series, "GET /api/serie/s2", AltaDeSerie, Alta, "GET /cfdi/xml/issued/id-1"], servidor.Rutas);
        Assert.Equal("""{"IdBranchOffice":"s1","Name":"F","Description":"ZURQEN","Folio":12}""", servidor.Peticiones[5].Cuerpo);
    }

    [Fact]
    public async Task Con_dos_sucursales_del_mismo_codigo_postal_basta_que_una_tenga_la_serie()
    {
        servidor.Sucursales[1].Series.Clear();
        servidor.Sucursales.Add(("22000", ["f"]));
        servidor.EnLugar = (r, _) => r == Alta ? FacturamaDeMentira.Contesta(HttpStatusCode.BadGateway) : null;

        await Timbrar();

        Assert.DoesNotContain(AltaDeSerie, servidor.Rutas);
        Assert.Equal(1, Altas);
    }

    [Fact]
    public async Task Si_no_acepta_la_serie_se_dice_lo_que_conteste_a_la_factura()
    {
        servidor.Sucursales[1].Series.Clear();
        Contesta(AltaDeSerie, HttpStatusCode.BadRequest, """{"Message":"Ya Existe esa Serie en esta sucursal"}""");

        Assert.Equal(
            new RespuestaDelPac.Rechazado("Facturama", "El atributo 'Serie' debe existir en la sucursal"), await Timbrar());
    }

    [Fact]
    public async Task Sin_lugar_de_expedicion_con_ese_codigo_postal_se_rechaza_sin_mandarla()
    {
        servidor.Sucursales.RemoveAt(1);

        Assert.Equal(
            new RespuestaDelPac.Rechazado(
                "Lugar de expedición",
                "Facturama no tiene un lugar de expedición con el código postal 22000. "
                + "Agrégalo en el perfil fiscal de su portal y timbra otra vez."),
            await Timbrar());
        Assert.Equal([Perfil, Listado, Sucursales], servidor.Rutas);
    }

    [Theory]
    [InlineData(Sucursales)]
    [InlineData(Series)]
    [InlineData(AltaDeSerie)]
    public async Task Si_no_se_puede_preparar_la_serie_no_se_manda(string ruta)
    {
        servidor.Sucursales[1].Series.Clear();
        Contesta(ruta, HttpStatusCode.InternalServerError);
        Assert.Equal(
            new RespuestaDelPac.SinRespuesta("Facturama contestó algo que no se esperaba (HTTP 500)."), await Timbrar());

        if (ruta != AltaDeSerie)
        {
            Contesta(ruta, HttpStatusCode.OK, "{}");
            Assert.Equal(new RespuestaDelPac.SinRespuesta("Facturama no contestó."), await Timbrar());
        }

        Assert.Equal(0, Altas);
    }

    [Fact]
    public async Task Si_contesta_que_ya_la_tenia_se_usa_ese_timbre()
    {
        servidor.Xmls["ya"] = [4];
        Contesta(Alta, HttpStatusCode.AlreadyReported, """{"Id":"ya"}""");

        Assert.Equal([4], Assert.IsType<RespuestaDelPac.Timbrado>(await Timbrar()).Xml);
    }

    [Fact]
    public async Task En_produccion_usa_el_otro_servidor()
    {
        await pac.TimbrarAsync(cfdi, Acceso(AmbienteDelPac.Produccion), default);

        Assert.Equal(6, servidor.Peticiones.Count);
        Assert.All(servidor.Peticiones, p => Assert.StartsWith("https://api.facturama.mx/", p.Url));
    }

    [Fact]
    public async Task Si_se_pierde_la_respuesta_el_reintento_la_encuentra_y_no_la_manda_otra_vez()
    {
        servidor.PierdeLaRespuesta = true;
        Assert.Equal(new RespuestaDelPac.SinRespuesta("Facturama no contestó."), await Timbrar());

        Assert.IsType<RespuestaDelPac.Timbrado>(await Timbrar());
        Assert.IsType<RespuestaDelPac.Timbrado>(await Buscar());
        Assert.Equal(1, Altas);
    }

    [Fact]
    public async Task Si_no_puede_buscar_no_la_manda()
    {
        Contesta(Listado, HttpStatusCode.InternalServerError);
        Assert.Equal(
            new RespuestaDelPac.SinRespuesta("Facturama contestó algo que no se esperaba (HTTP 500)."), await Timbrar());

        Contesta(Listado, HttpStatusCode.OK, """{"Message":"x"}""");
        Assert.IsType<RespuestaDelPac.SinRespuesta>(await Timbrar());

        Contesta(Listado, HttpStatusCode.OK, "<html>");
        Assert.Equal(new RespuestaDelPac.SinRespuesta("Facturama no contestó."), await Timbrar());
        Assert.Equal(0, Altas);
    }

    [Fact]
    public async Task Timbrada_pero_sin_poder_bajar_su_XML_se_reintenta()
    {
        servidor.EnLugar = (r, vez) => r.Contains("/xml/") && vez == 1 ? FacturamaDeMentira.Contesta(HttpStatusCode.Unauthorized) : null;

        Assert.Equal(
            new RespuestaDelPac.SinRespuesta("Facturama timbró la factura, pero no entregó su XML."), await Timbrar());
        Assert.IsType<RespuestaDelPac.Timbrado>(await Timbrar());
        Assert.Equal(1, Altas);
    }

    [Theory]
    [InlineData("""{"Message":"La solicitud no es válida.","ModelState":{"a":["El RFC no existe."],"b":["El RFC no existe.","  ","Falta el uso."]}}""", "El RFC no existe. Falta el uso.")]
    [InlineData("""{"Message":" El CFDI está mal. ","ModelState":{}}""", "El CFDI está mal.")]
    [InlineData("""{"Message":null,"ModelState":{"a":"x"}}""", "Facturama no aceptó la factura y no dijo por qué.")]
    [InlineData("[]", "Facturama no aceptó la factura y no dijo por qué.")]
    [InlineData("""{"Message":"El folio no es válido."}""", "El folio no es válido.")]
    public async Task Un_dato_mal_es_un_rechazo_con_lo_que_hay_que_corregir(string cuerpo, string motivo)
    {
        Contesta(Alta, HttpStatusCode.BadRequest, cuerpo);

        Assert.Equal(new RespuestaDelPac.Rechazado("Facturama", motivo), await Timbrar());
        // Antes de decir que no está timbrada, lo comprueba.
        Assert.Equal([Perfil, Listado, Sucursales, Series, Alta, Listado], servidor.Rutas);
    }

    [Fact]
    public async Task Si_no_la_acepta_porque_ya_la_tenia_regresa_su_timbre()
    {
        servidor.EnLugar = (r, _) =>
        {
            if (r != Alta)
            {
                return null;
            }

            YaHay();
            servidor.Xmls["ya"] = [1, 2, 3];
            return FacturamaDeMentira.Contesta(HttpStatusCode.BadRequest, """{"Message":"Folio duplicado."}""");
        };

        Assert.Equal([1, 2, 3], Assert.IsType<RespuestaDelPac.Timbrado>(await Timbrar()).Xml);
    }

    [Fact]
    public async Task Si_no_la_acepta_y_no_se_puede_comprobar_no_se_da_por_rechazada()
    {
        servidor.EnLugar = (r, vez) => (r, vez) switch
        {
            (Alta, _) => FacturamaDeMentira.Contesta(HttpStatusCode.BadRequest, """{"Message":"x"}"""),
            (Listado, 2) => FacturamaDeMentira.Contesta(HttpStatusCode.BadGateway),
            _ => null,
        };

        Assert.IsType<RespuestaDelPac.SinRespuesta>(await Timbrar());
    }

    [Theory]
    [InlineData("Tu suscripción venció.")]
    [InlineData("Suscripcion inactiva")]
    [InlineData("No tienes folios disponibles.")]
    [InlineData("Los timbres están agotados")]
    public async Task Sin_folios_o_sin_suscripcion_es_problema_de_la_cuenta(string mensaje)
    {
        Contesta(Alta, HttpStatusCode.BadRequest, JsonSerializer.Serialize(new { Message = mensaje }));

        Assert.Equal(new RespuestaDelPac.CuentaConProblema($"Facturama: {mensaje}"), await Timbrar());
    }

    public static TheoryData<HttpStatusCode, string> DeLaCuenta => new()
    {
        { HttpStatusCode.Unauthorized, "Facturama no reconoce el usuario o la contraseña, o la suscripción no está activa." },
        { HttpStatusCode.Forbidden, "Facturama no le permite timbrar a la cuenta. Revisa la suscripción en su portal." },
        { HttpStatusCode.PaymentRequired, "Facturama no le permite timbrar a la cuenta. Revisa la suscripción en su portal." },
    };

    [Theory]
    [MemberData(nameof(DeLaCuenta))]
    public async Task Sin_acceso_se_detiene_la_cuenta_en_cualquier_paso(HttpStatusCode codigo, string motivo)
    {
        servidor.Sucursales[1].Series.Clear();
        foreach (var ruta in new[] { Perfil, Listado, Sucursales, Series, AltaDeSerie, Alta })
        {
            Contesta(ruta, codigo);
            Assert.Equal(new RespuestaDelPac.CuentaConProblema(motivo), await Timbrar());
        }

        Contesta(Perfil, codigo);
        Assert.Equal(new RespuestaDelPac.CuentaConProblema(motivo), await Buscar());
        Assert.Equal(motivo, await pac.ProbarAsync(Acceso(), Crear.Emisor, default));
    }

    [Theory]
    [InlineData(HttpStatusCode.TooManyRequests)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    [InlineData(HttpStatusCode.Found)]
    public async Task Cualquier_otra_respuesta_al_mandarla_no_dice_si_se_timbro(HttpStatusCode codigo)
    {
        Contesta(Alta, codigo);

        Assert.Equal(
            new RespuestaDelPac.SinRespuesta($"Facturama contestó algo que no se esperaba (HTTP {(int)codigo})."), await Timbrar());
    }

    [Fact]
    public async Task La_cuenta_tiene_que_ser_de_la_empresa()
    {
        async Task Revisa(object perfil, string? problema)
        {
            servidor.Perfil = perfil;
            Assert.Equal(problema, await pac.ProbarAsync(Acceso(), Crear.Emisor, default));
            if (problema is not null)
            {
                Assert.Equal(new RespuestaDelPac.CuentaConProblema(problema), await Timbrar());
                Assert.Equal(new RespuestaDelPac.CuentaConProblema(problema), await Buscar());
            }
        }

        await Revisa(
            new { Rfc = "EKU9003173C9", FiscalRegime = "601" },
            "La cuenta de Facturama es del RFC EKU9003173C9 y la empresa es ABC010101AB1. Usa la cuenta de la empresa.");
        await Revisa(
            new { Rfc = (string?)null },
            "La cuenta de Facturama no tiene RFC. Completa ahí el perfil fiscal y sube el CSD de la empresa.");
        await Revisa(
            new { Rfc = "ABC010101AB1", FiscalRegime = "612" },
            "El régimen fiscal en Facturama no es 601, el de la empresa. Corrígelo en su portal.");
        await Revisa(new { Rfc = "abc010101ab1", FiscalRegime = "601 - General de Ley" }, null);
        Assert.Equal(0, Altas);
        Assert.DoesNotContain(Listado, servidor.Rutas);
    }

    [Fact]
    public async Task Una_igual_que_ya_estaba_es_la_nuestra_aunque_este_cancelada()
    {
        servidor.Xmls["ya"] = [7];
        YaHay(rfc: "xyz010101ab1", total: "1160.00", fecha: "2027-01-04T23:05:09Z", estado: "canceled", serie: "f", folio: 12);

        Assert.Equal([7], Assert.IsType<RespuestaDelPac.Timbrado>(await Timbrar()).Xml);
        Assert.Equal([7], Assert.IsType<RespuestaDelPac.Timbrado>(await Buscar()).Xml);
        Assert.Equal(0, Altas);
    }

    [Fact]
    public async Task Si_todavia_no_dice_que_la_timbro_se_espera_y_si_es_invalida_se_manda()
    {
        YaHay(uuid: null, estado: "unanswered");
        Assert.Equal(
            new RespuestaDelPac.SinRespuesta("Facturama tiene la factura, pero todavía no dice si la timbró."), await Timbrar());
        Assert.Equal(0, Altas);

        servidor.Facturas.Clear();
        YaHay(uuid: null, estado: "invalid");
        Assert.IsType<RespuestaDelPac.NoEncontrado>(await Buscar());
        Assert.IsType<RespuestaDelPac.Timbrado>(await Timbrar());
    }

    [Theory]
    [InlineData("OTR010101AB1", "5", "2025-01-01T00:00:00")]
    [InlineData("OTR010101AB1", "1160", "2026-12-31T23:05:08")]
    // Del mismo cliente y por lo mismo, pero de otros días.
    [InlineData("XYZ010101AB1", "1160", "2025-12-31T23:05:09-06:00")]
    [InlineData("XYZ010101AB1", "1160", "2027-01-04T23:05:10")]
    [InlineData("", "5", "2026-12-27T23:05:08")]
    public async Task Si_el_folio_lo_tiene_otra_factura_se_rechaza_sin_mandarla(string rfc, string total, string fecha)
    {
        YaHay(rfc: rfc, total: total, fecha: fecha);

        Assert.Equal(
            new RespuestaDelPac.Rechazado(
                "Folio repetido",
                "En Facturama ya hay otra factura con el folio F12. Descarta esta y hazla otra vez con una serie que no se use ahí."),
            await Timbrar());
        // Y la nuestra, con seguridad, no se timbró.
        Assert.IsType<RespuestaDelPac.NoEncontrado>(await Buscar());
        Assert.Equal(0, Altas);
    }

    [Theory]
    [InlineData("XYZ010101AB1", "5", "2026-12-27T23:05:09")]
    [InlineData("OTR010101AB1", "1160", "2026-12-31T23:05:09-06:00")]
    [InlineData("", "1160", "2027-01-01T00:00:00")]
    [InlineData("OTR010101AB1", "1160", "")]
    [InlineData("XYZ010101AB1", "x", "2026-12-31T23:05:09")]
    public async Task Si_solo_se_parece_no_se_manda_ni_se_da_por_buena(string rfc, string total, string fecha)
    {
        YaHay(rfc: rfc, total: total, fecha: fecha);
        // Aunque además haya otra que seguro no es.
        YaHay(rfc: "OTR010101AB1", total: 5m, fecha: "2025-01-01T00:00:00");

        var esperada = new RespuestaDelPac.SinRespuesta(
            "En Facturama hay una factura con el folio F12 que se parece a esta, pero no es igual. Revísala en su portal.");
        Assert.Equal(esperada, await Timbrar());
        Assert.Equal(esperada, await Buscar());
        Assert.Equal(0, Altas);
    }

    [Fact]
    public async Task Busca_en_todas_las_paginas_y_no_confia_en_el_filtro()
    {
        for (var i = 0; i < 12; i++)
        {
            YaHay(serie: i % 2 == 0 ? "G" : "F", folio: i % 2 == 0 ? "12" : "13");
        }

        Assert.IsType<RespuestaDelPac.NoEncontrado>(await Buscar());
        servidor.Xmls["ya"] = [9];
        YaHay();
        Assert.IsType<RespuestaDelPac.Timbrado>(await Timbrar());
        Assert.Equal(0, Altas);

        while (servidor.Facturas.Count < 200)
        {
            YaHay(serie: "G");
        }

        servidor.Peticiones.Clear();
        Assert.Equal(
            new RespuestaDelPac.SinRespuesta("Facturama regresó demasiadas facturas al buscar el folio."), await Timbrar());
        Assert.Equal(20, servidor.Rutas.Count(r => r == Listado));
    }

    [Fact]
    public async Task Sin_red_no_se_sabe_nada_y_si_lo_detienen_se_detiene()
    {
        servidor.EnLugar = (_, _) => throw new TaskCanceledException("Tardó de más.");
        Assert.Equal(new RespuestaDelPac.SinRespuesta("Facturama no contestó."), await Timbrar());
        Assert.Equal(new RespuestaDelPac.SinRespuesta("Facturama no contestó."), await Buscar());
        Assert.Equal("Facturama no contestó.", await pac.ProbarAsync(Acceso(), Crear.Emisor, default));

        Contesta(Perfil, HttpStatusCode.InternalServerError);
        Assert.Equal(
            "Facturama contestó algo que no se esperaba (HTTP 500).", await pac.ProbarAsync(Acceso(), Crear.Emisor, default));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => pac.TimbrarAsync(cfdi, Acceso(), new CancellationToken(canceled: true)));
    }

    [Fact]
    public void La_solicitud_lleva_los_datos_de_la_factura_y_no_el_emisor()
    {
        var solicitud = JsonDocument.Parse(cfdi.Solicitud!).RootElement;

        Assert.True(JsonElement.DeepEquals(
            JsonDocument.Parse("""
                {
                  "NameId": "1", "CfdiType": "I", "Serie": "F", "Folio": "12", "Date": "2026-12-31T23:05:09",
                  "ExpeditionPlace": "22000", "Exportation": "01", "Currency": "MXN", "PaymentForm": "03", "PaymentMethod": "PUE",
                  "Receiver": {
                    "Rfc": "XYZ010101AB1", "Name": "ACEROS DEL NORTE", "CfdiUse": "G03", "FiscalRegime": "601", "TaxZipCode": "64000"
                  },
                  "Items": [{
                    "ProductCode": "43211503", "Description": "Laptop", "UnitCode": "H87", "UnitPrice": 1000.00, "Quantity": 1,
                    "Subtotal": 1000.00, "TaxObject": "02", "Total": 1160.00, "IdentificationNumber": "LAP-01",
                    "Taxes": [{ "Name": "IVA", "Base": 1000.00, "Rate": 0.160000, "Total": 160.00, "IsRetention": false }]
                  }]
                }
                """).RootElement,
            solicitud), solicitud.ToString());
    }

    [Fact]
    public void RF_FAC_12_la_solicitud_lleva_el_descuento_de_cada_partida()
    {
        var partidas = JsonDocument.Parse(De(Crear.EmitidaConDescuentos()).Solicitud!).RootElement.GetProperty("Items");

        Assert.Equal(
            [(1000m, 145m, 991.80m), (100m, 5m, 95m)],
            partidas.EnumerateArray().Select(p => (
                p.GetProperty("Subtotal").GetDecimal(), p.GetProperty("Discount").GetDecimal(), p.GetProperty("Total").GetDecimal())));
        Assert.Equal(855m, partidas[0].GetProperty("Taxes")[0].GetProperty("Base").GetDecimal());
    }

    [Fact]
    public void RF_FAC_14_la_solicitud_lleva_el_periodo_solo_si_es_global()
    {
        var periodo = JsonDocument.Parse(De(Crear.GlobalEmitida()).Solicitud!).RootElement.GetProperty("GlobalInformation");

        Assert.Equal("""{"Periodicity":"04","Months":"12","Year":"2026"}""", periodo.GetRawText());
        Assert.False(JsonDocument.Parse(De(Crear.Emitida()).Solicitud!).RootElement.TryGetProperty("GlobalInformation", out _));
    }

    [Fact]
    public void La_solicitud_dice_cada_impuesto_como_lo_llama_Facturama()
    {
        var sinImpuestos = Crear.Producto("Donativo", 10m) with { ObjetoImp = "01", Impuestos = [], NumeroIdentificacion = null };
        var partidas = JsonDocument.Parse(De(Crear.Emitida(
            null,
            Crear.Producto("Honorarios", 100m, Crear.Iva16, Crear.RetencionDeIsr, Crear.RetencionDeIva),
            Crear.Producto("Libro", 50m, Crear.IvaExento),
            sinImpuestos)).Solicitud!).RootElement.GetProperty("Items");

        Assert.Equal(
            [("IVA", 16m, false), ("ISR", 1.25m, true), ("IVA RET", 10.67m, true)],
            partidas[0].GetProperty("Taxes").EnumerateArray()
                .Select(t => (t.GetProperty("Name").GetString()!, t.GetProperty("Total").GetDecimal(), t.GetProperty("IsRetention").GetBoolean())));
        Assert.Equal(104.08m, partidas[0].GetProperty("Total").GetDecimal());
        var exento = partidas[1].GetProperty("Taxes")[0];
        Assert.Equal(
            ("IVA Exento", 50m, 0m, 0m),
            (exento.GetProperty("Name").GetString(), exento.GetProperty("Base").GetDecimal(), exento.GetProperty("Rate").GetDecimal(), exento.GetProperty("Total").GetDecimal()));
        Assert.False(partidas[2].TryGetProperty("Taxes", out _));
        Assert.False(partidas[2].TryGetProperty("IdentificationNumber", out _));
    }

    [Fact]
    public void Un_impuesto_que_no_se_sabe_mandar_no_se_calla()
    {
        var xml = XDocument.Parse(Encoding.UTF8.GetString(cfdi.Xml).Replace("Impuesto=\"002\"", "Impuesto=\"003\""));

        var falla = Assert.Throws<NotSupportedException>(() => pac.Solicitud(xml));
        Assert.Equal("Falta decir cómo se le manda a Facturama el impuesto (003, Tasa, False).", falla.Message);
    }

    [Fact]
    public void Se_ofrece_en_los_dos_ambientes_con_usuario_y_contrasena()
    {
        Assert.Equal(("Facturama", "Facturama"), (pac.Clave, pac.Nombre));
        Assert.Equal([AmbienteDelPac.Pruebas, AmbienteDelPac.Produccion], pac.Ambientes);
        Assert.Equal([FormaDeAcceso.UsuarioYContrasena], pac.FormasDeAcceso);
    }

    [Fact]
    public void El_cliente_HTTP_tiene_limite_de_tiempo_y_de_tamano()
    {
        var servicios = new ServiceCollection();
        servicios.AgregarFacturama();
        using var proveedor = servicios.BuildServiceProvider();

        Assert.IsType<PacFacturama>(Assert.Single(proveedor.GetServices<IProveedorTimbrado>()));
        using var cliente = proveedor.GetRequiredService<IHttpClientFactory>().CreateClient(PacFacturama.Cliente);
        Assert.Equal((TimeSpan.FromSeconds(30), 5L * 1024 * 1024), (cliente.Timeout, cliente.MaxResponseContentBufferSize));
        Assert.Equal("ZURQEN/1.0", cliente.DefaultRequestHeaders.UserAgent.ToString());

        // Las credenciales no siguen a otro servidor.
        var manejador = proveedor.GetRequiredService<IHttpMessageHandlerFactory>().CreateHandler(PacFacturama.Cliente);
        while (manejador is DelegatingHandler { InnerHandler: { } dentro })
        {
            manejador = dentro;
        }

        var primario = Assert.IsType<SocketsHttpHandler>(manejador);
        Assert.Equal((false, false), (primario.AllowAutoRedirect, primario.UseCookies));
    }
}
