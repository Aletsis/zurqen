using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio;
using Zurqen.Compartido.Dominio.CatalogosSat;
using Zurqen.Fiscal.Aplicacion.Catalogos;
using Zurqen.Fiscal.Aplicacion.Cfdi;
using Zurqen.Fiscal.Contratos.Cfdi;
using Zurqen.Fiscal.Contratos.Impuestos;
using Zurqen.Fiscal.Dominio.Catalogos;
using static Zurqen.Fiscal.Tests.Soporte.BaseDePruebas;

namespace Zurqen.Fiscal.Tests.Aplicacion;

/// <summary>RF-FIS-04: lo que el SAT exige que combine en un CFDI de ingreso, con las claves como las publica.</summary>
public sealed class ReglasDelCfdiTests
{
    private static readonly DateOnly Hoy = new(2026, 12, 22);

    private static readonly ImpuestoPorCalcular Iva16 = new("002", "Tasa", 0.16m);

    private static readonly DatosDelCfdi Correctos = new(
        Hoy,
        new EmisorDelCfdi(Rfc.Crear("ABCD010101AB1").Valor, "626", "64000"),
        new ReceptorDelCfdi(Rfc.Crear("ABC010101AB1").Valor, "601", "06600", "G03"),
        "PUE",
        "03",
        [new ClavesDePartida("43211503", "H87", "02", [Iva16], [])]);

    private static readonly ImpuestoPorCalcular Iva8 = new("002", "Tasa", 0.08m);

    private static readonly EmisorDelCfdi Fronterizo =
        Correctos.Emisor with { CodigoPostal = "32000", EstimuloFronterizo = EstimuloFronterizo.Norte };

    private static Task<ErrorDeValidacion?> Revisar(DatosDelCfdi datos, CatalogosDePrueba? catalogos = null) =>
        new ReglasDelCfdi(catalogos ?? new CatalogosDePrueba()).RevisarAsync(datos, default);

    private static async Task<(string Campo, string Mensaje)> ErrorUnico(DatosDelCfdi datos)
    {
        var (campo, mensajes) = Assert.Single((await Revisar(datos))!.Errores);
        return (campo, Assert.Single(mensajes));
    }

    private static DatosDelCfdi ConPartida(Func<ClavesDePartida, ClavesDePartida> cambio) =>
        Correctos with { Partidas = [Correctos.Partidas[0], cambio(Correctos.Partidas[0])] };

    [Fact]
    public async Task Un_cfdi_correcto_no_tiene_errores()
    {
        Assert.Null(await Revisar(Correctos));
        Assert.Null(await Revisar(Correctos with { MetodoPago = "PPD", FormaPago = "99" }));
    }

    [Fact]
    public async Task RF_FAC_14_admite_la_factura_global_al_publico_en_general() =>
        Assert.Null(await Revisar(Correctos with
        {
            Receptor = new(Rfc.Reconstituir(Rfc.PublicoEnGeneral), "616", "64000", "S01"),
            FormaPago = "01",
            Partidas = [new ClavesDePartida("01010101", "ACT", "02", [Iva16], [])],
        }));

    [Fact]
    public async Task Las_claves_se_buscan_en_la_fecha_del_cfdi_y_una_sola_vez()
    {
        var catalogos = new CatalogosDePrueba();

        Assert.Null(await Revisar(ConPartida(p => p), catalogos));
        Assert.Equal(catalogos.Pedidas.Distinct(), catalogos.Pedidas);

        Assert.Equal(
            ("partidas.1.claveUnidad", "La clave de unidad VIEJA no está vigente en el catálogo del SAT."),
            await ErrorUnico(ConPartida(p => p with { ClaveUnidad = "VIEJA" })));
        Assert.DoesNotContain(
            "partidas.1.claveUnidad",
            (await Revisar(ConPartida(p => p with { ClaveUnidad = "VIEJA" }) with { Fecha = new(2023, 6, 1) }))?.Errores.Keys ?? []);
    }

    [Fact]
    public async Task El_uso_se_admite_con_el_regimen_y_el_tipo_de_persona_de_quien_recibe()
    {
        Assert.Equal(
            ("receptor.usoCfdi", "El uso G03 (Gastos en general) no se admite con el régimen fiscal 616. Elige otro uso."),
            await ErrorUnico(Correctos with
            {
                Receptor = new(Rfc.Crear("ABCD010101AB1").Valor, "616", "06600", "G03"),
            }));
        Assert.Equal(
            ("receptor.regimenFiscal",
                "El régimen 626 (RESICO) no aplica a una persona moral, que es lo que indica el RFC."),
            await ErrorUnico(Correctos with { Receptor = Correctos.Receptor with { RegimenFiscal = "626" } }));
        Assert.Equal(
            ("receptor.usoCfdi", "El uso CP01 es solo para recibos de pago. Elige el que pide el cliente."),
            await ErrorUnico(Correctos with { Receptor = Correctos.Receptor with { UsoCfdi = "CP01" } }));
    }

    [Fact]
    public async Task Emisor_y_receptor_llevan_regimen_y_codigo_postal_vigentes()
    {
        var error = await Revisar(Correctos with
        {
            Emisor = Correctos.Emisor with { RegimenFiscal = "601", CodigoPostal = "99999" },
            Receptor = Correctos.Receptor with { CodigoPostal = "88888", UsoCfdi = "X99" },
        });

        Assert.Equal(
            new Dictionary<string, string[]>
            {
                ["emisor.regimenFiscal"] =
                    ["El régimen 601 (General de Ley) no aplica a una persona física, que es lo que indica el RFC."],
                ["emisor.codigoPostal"] = ["El código postal 99999 no está vigente en el catálogo del SAT."],
                ["receptor.codigoPostal"] = ["El código postal 88888 no está vigente en el catálogo del SAT."],
                ["receptor.usoCfdi"] = ["El uso de CFDI X99 no está vigente en el catálogo del SAT."],
            },
            error!.Errores);
    }

    [Theory]
    [InlineData("PPD", "03", "formaPago",
        "Una factura a crédito (PPD) lleva la forma de pago 99, por definir: la real va en cada cobro.")]
    [InlineData("PUE", "99", "formaPago",
        "Una factura de contado (PUE) lleva la forma en que se paga, no 99 (por definir).")]
    [InlineData("PPD", "77", "formaPago", "La forma de pago 77 no está vigente en el catálogo del SAT.")]
    [InlineData("XXX", "03", "metodoPago", "El método de pago XXX no está vigente en el catálogo del SAT.")]
    public async Task La_forma_de_pago_va_segun_el_metodo(string metodo, string forma, string campo, string mensaje) =>
        Assert.Equal((campo, mensaje), await ErrorUnico(Correctos with { MetodoPago = metodo, FormaPago = forma }));

    [Fact]
    public async Task Las_claves_de_cada_partida_estan_vigentes()
    {
        var error = await Revisar(ConPartida(p => p with { ClaveProdServ = "00000000", ClaveUnidad = "ZZ", ObjetoImp = "09" }));

        Assert.Equal(
            new Dictionary<string, string[]>
            {
                ["partidas.1.claveProdServ"] =
                    ["La clave de producto o servicio 00000000 no está vigente en el catálogo del SAT."],
                ["partidas.1.claveUnidad"] = ["La clave de unidad ZZ no está vigente en el catálogo del SAT."],
                ["partidas.1.objetoImp"] = ["El objeto de impuesto 09 no está vigente en el catálogo del SAT."],
            },
            error!.Errores);
    }

    [Theory]
    [InlineData("002", "Tasa", "0.16", true)]
    [InlineData("002", "Tasa", "0.08", true)]
    [InlineData("002", "Tasa", "0", true)]
    [InlineData("002", "Exento", null, true)]
    [InlineData("002", "Tasa", "0.11", false)]
    [InlineData("002", "Tasa", "0.265", false)] // Solo es de IEPS.
    [InlineData("002", "Cuota", "0.16", false)]
    [InlineData("001", "Tasa", "0.16", false)]
    [InlineData("003", "Tasa", "0.265", false)] // El IEPS no entra en la V1.
    public async Task Un_traslado_lleva_una_tasa_fija_del_catalogo(string impuesto, string factor, string? tasa, bool vigente)
    {
        var datos = ConPartida(p => p with { Traslados = [Impuesto(impuesto, factor, tasa)] }) with { Emisor = Fronterizo };

        if (vigente)
        {
            Assert.Null(await Revisar(datos));
        }
        else
        {
            Assert.Equal(
                ("partidas.1.traslados", "La tasa de un impuesto trasladado no está vigente en el catálogo del SAT."),
                await ErrorUnico(datos));
        }
    }

    /// <summary>RF-FIS-03: el SAT publica un rango para cada una.</summary>
    [Theory]
    [InlineData("001", "0.0125", true)]
    [InlineData("001", "0", true)]
    [InlineData("001", "0.35", true)]
    [InlineData("001", "0.350001", false)]
    [InlineData("002", "0.106667", true)]
    [InlineData("002", "0.16", true)]
    [InlineData("002", "0.17", false)]
    public async Task Una_retencion_cae_en_el_rango_del_catalogo(string impuesto, string tasa, bool vigente)
    {
        var datos = ConPartida(p => p with { Retenciones = [Impuesto(impuesto, "Tasa", tasa)] });

        if (vigente)
        {
            Assert.Null(await Revisar(datos));
        }
        else
        {
            Assert.Equal(
                ("partidas.1.retenciones", "La tasa de un impuesto retenido no está vigente en el catálogo del SAT."),
                await ErrorUnico(datos));
        }
    }

    /// <summary>RF-FIS-05: 1 es la frontera norte, 2 la sur y 0 ninguna, como lo publica el SAT.</summary>
    [Theory]
    [InlineData("32000", EstimuloFronterizo.Norte, null, null)]
    [InlineData("32000", EstimuloFronterizo.Ambos, null, null)]
    [InlineData("77000", EstimuloFronterizo.Sur, null, null)]
    [InlineData("77000", EstimuloFronterizo.Ambos, null, null)]
    [InlineData("32000", EstimuloFronterizo.Sur, "emisor.codigoPostal",
        "El código postal 32000 es de la frontera norte y la empresa no indicó ese estímulo.")]
    [InlineData("77000", EstimuloFronterizo.Norte, "emisor.codigoPostal",
        "El código postal 77000 es de la frontera sur y la empresa no indicó ese estímulo.")]
    [InlineData("64000", EstimuloFronterizo.Ambos, "emisor.codigoPostal",
        "El código postal 64000 no está en la región fronteriza: desde ahí no se factura con IVA de 8 %.")]
    [InlineData("99999", EstimuloFronterizo.Norte, "emisor.codigoPostal",
        "El código postal 99999 no está vigente en el catálogo del SAT.")]
    [InlineData("64000", EstimuloFronterizo.Ninguno, "emisor.estimuloFronterizo",
        "Para facturar con IVA de 8 %, indica qué estímulo fronterizo tiene.")]
    public async Task El_IVA_de_8_exige_el_estimulo_y_expedir_en_esa_frontera(
        string codigoPostal, EstimuloFronterizo estimulo, string? campo, string? mensaje)
    {
        var datos = ConPartida(p => p with { Traslados = [Iva8] }) with
        {
            Emisor = Correctos.Emisor with { CodigoPostal = codigoPostal, EstimuloFronterizo = estimulo },
        };

        if (campo is null)
        {
            Assert.Null(await Revisar(datos));
        }
        else
        {
            Assert.Equal((campo, mensaje), await ErrorUnico(datos));
        }
    }

    [Fact]
    public async Task El_IVA_de_8_exige_una_clave_de_producto_que_lo_admita()
    {
        var software = ConPartida(p => p with { ClaveProdServ = "43232110" });
        Assert.Null(await Revisar(software));

        Assert.Equal(
            ("partidas.1.claveProdServ", "El SAT no admite IVA de 8 % con la clave 43232110. Usa otra tasa de IVA."),
            await ErrorUnico(ConPartida(p => p with { ClaveProdServ = "43232110", Traslados = [Iva8] }) with { Emisor = Fronterizo }));
        Assert.Equal(
            ("partidas.1.claveProdServ", "La clave de producto o servicio 00000000 no está vigente en el catálogo del SAT."),
            await ErrorUnico(ConPartida(p => p with { ClaveProdServ = "00000000", Traslados = [Iva8] }) with { Emisor = Fronterizo }));
    }

    private static ImpuestoPorCalcular Impuesto(string impuesto, string factor, string? tasa) =>
        new(impuesto, factor, tasa is null ? null : decimal.Parse(tasa, System.Globalization.CultureInfo.InvariantCulture));

    /// <summary>Un extracto de los catálogos, que respeta el catálogo y la fecha y recuerda qué claves se pidieron.</summary>
    private sealed class CatalogosDePrueba : IConsultaDeCatalogos
    {
        private readonly List<ClaveDeCatalogo> claves =
        [
            Clave(CatalogoSat.RegimenFiscal, "601", "General de Ley", ("fisica", "false"), ("moral", "true")),
            Clave(CatalogoSat.RegimenFiscal, "616", "Sin obligaciones fiscales", ("fisica", "true"), ("moral", "false")),
            Clave(CatalogoSat.RegimenFiscal, "626", "RESICO", ("fisica", "true"), ("moral", "false")),
            Clave(CatalogoSat.UsoCfdi, "G03", "Gastos en general",
                ("fisica", "true"), ("moral", "true"), ("regimenesReceptor", "601,612,626")),
            Clave(CatalogoSat.UsoCfdi, "S01", "Sin efectos fiscales", ("fisica", "true"), ("moral", "true"), ("regimenesReceptor", "601,616")),
            Clave(CatalogoSat.CodigoPostal, "64000", "Nuevo León", ("estimuloFranjaFronteriza", "0")),
            Clave(CatalogoSat.CodigoPostal, "32000", "Chihuahua", ("estimuloFranjaFronteriza", "1")),
            Clave(CatalogoSat.CodigoPostal, "77000", "Quintana Roo", ("estimuloFranjaFronteriza", "2")),
            Clave(CatalogoSat.CodigoPostal, "06600", "Ciudad de México"),
            Clave(CatalogoSat.MetodoPago, "PUE", "Pago en una sola exhibición"),
            Clave(CatalogoSat.MetodoPago, "PPD", "Pago en parcialidades o diferido"),
            Clave(CatalogoSat.FormaPago, "01", "Efectivo"),
            Clave(CatalogoSat.FormaPago, "03", "Transferencia"),
            Clave(CatalogoSat.FormaPago, "99", "Por definir"),
            Clave(CatalogoSat.ClaveProdServ, "43211503", "Computadores notebook", ("estimuloFranjaFronteriza", "1")),
            Clave(CatalogoSat.ClaveProdServ, "43232110", "Software de hoja de cálculo", ("estimuloFranjaFronteriza", "0")),
            Clave(CatalogoSat.ClaveProdServ, "01010101", "No existe en el catálogo", ("estimuloFranjaFronteriza", "0")),
            Clave(CatalogoSat.ClaveUnidad, "ACT", "Actividad"),
            Clave(CatalogoSat.ClaveUnidad, "H87", "Pieza"),
            ClaveDeCatalogo.Crear(
                CatalogoSat.ClaveUnidad, Leida("VIEJA", "Retirada", hasta: new DateOnly(2023, 12, 31)), DateTimeOffset.UnixEpoch),
            Clave(CatalogoSat.ObjetoImp, "02", "Sí objeto de impuesto"),
            Tasa("0.000000", null, "IVA", traslado: true, retencion: false),
            Tasa("0.160000", null, "IVA", traslado: true, retencion: false),
            Tasa("0.080000", null, "IVA Crédito aplicado del 50%", traslado: true, retencion: false),
            Tasa("0.160000", "0.000000", "IVA", traslado: false, retencion: true),
            Tasa("0.350000", "0.000000", "ISR", traslado: false, retencion: true),
            Tasa("0.265000", null, "IEPS", traslado: true, retencion: true),
        ];

        public List<(CatalogoSat, string)> Pedidas { get; } = [];

        public Task<IReadOnlyList<ClaveDeCatalogo>> ObtenerVigentesAsync(
            CatalogoSat catalogo, string clave, DateOnly fecha, CancellationToken ct)
        {
            Pedidas.Add((catalogo, clave));
            return Vigentes(c => c.Catalogo == catalogo && c.Clave == clave, fecha);
        }

        public Task<IReadOnlyList<ClaveDeCatalogo>> ListarAsync(
            CatalogoSat catalogo, IReadOnlyList<string> palabras, DateOnly? vigentesAl, SolicitudDePagina pagina, CancellationToken ct)
        {
            Assert.Empty(palabras);
            Assert.Equal((null, SolicitudDePagina.LimiteMaximo), (pagina.DespuesDe, pagina.Limite));
            return Vigentes(c => c.Catalogo == catalogo, vigentesAl!.Value);
        }

        public Task<IReadOnlyList<ClaveDeCatalogo>> SugerirAsync(
            CatalogoSat catalogo, string texto, DateOnly vigentesAl, int maximo, CancellationToken ct) =>
            throw new NotSupportedException();

        private Task<IReadOnlyList<ClaveDeCatalogo>> Vigentes(Func<ClaveDeCatalogo, bool> filtro, DateOnly fecha) =>
            Task.FromResult<IReadOnlyList<ClaveDeCatalogo>>(
                [.. claves.Where(filtro).Where(c => c.AClaveSat().EstaVigenteEl(fecha))]);

        private static ClaveDeCatalogo Tasa(string maximo, string? minimo, string impuesto, bool traslado, bool retencion)
        {
            List<(string, string)> atributos =
            [
                ("maximo", maximo), ("impuesto", impuesto), ("factor", "Tasa"),
                ("traslado", traslado ? "true" : "false"), ("retencion", retencion ? "true" : "false"),
            ];
            if (minimo is not null)
            {
                atributos.Add(("minimo", minimo));
            }

            return Clave(CatalogoSat.TasaOCuota, maximo, impuesto, [.. atributos]);
        }

        private static ClaveDeCatalogo Clave(
            CatalogoSat catalogo, string clave, string descripcion, params (string Nombre, string Valor)[] atributos) =>
            ClaveDeCatalogo.Crear(
                catalogo,
                Leida(clave, descripcion, atributos: atributos.ToDictionary(a => a.Nombre, a => a.Valor)),
                DateTimeOffset.UnixEpoch);
    }
}
