using Zurqen.Compartido.Dominio.CatalogosSat;
using Zurqen.Compartido.Dominio;
using Zurqen.Fiscal.Dominio.Catalogos;
using Zurqen.Fiscal.Tests.Soporte;

namespace Zurqen.Fiscal.Tests.Dominio;

/// <summary>RF-FIS-01: interpretación del catCFDI.xls con un extracto del archivo real del SAT.</summary>
public sealed class InterpreteDeCatalogosTests
{
    // Uno por prueba, no estático: las pruebas de mutación activan cada mutante en el mismo proceso, y un resultado
    // guardado una sola vez no volvería a pasar por el código mutado.
    private readonly IReadOnlyList<CatalogoLeido> Leidos =
        InterpreteDeCatalogos.Interpretar(LibroEnMemoria.DelExtracto()).Valor;

    private CatalogoLeido De(CatalogoSat catalogo) => Leidos.Single(c => c.Catalogo == catalogo);

    private ClaveLeida Clave(CatalogoSat catalogo, string clave) => De(catalogo).Claves.Single(c => c.Clave == clave);

    [Fact]
    public void Lee_todos_los_catalogos_de_la_V1_una_vez()
    {
        Assert.Equal(Enum.GetValues<CatalogoSat>().Order(), Leidos.Select(c => c.Catalogo).Order());
    }

    [Fact]
    public void Lee_el_bloque_de_version_de_cada_hoja()
    {
        Assert.Equal(new VersionDelSat("4", "0", new DateOnly(2024, 12, 13), new DateOnly(2022, 1, 1)),
            De(CatalogoSat.ObjetoImp).Version);
        Assert.Equal(new VersionDelSat("1", "0", null, new DateOnly(2022, 1, 1)), De(CatalogoSat.FormaPago).Version);
        Assert.Equal(new VersionDelSat("1", "8", new DateOnly(2026, 1, 22), new DateOnly(2022, 1, 1)),
            De(CatalogoSat.CodigoPostal).Version);
    }

    [Fact]
    public void Completa_los_ceros_que_Excel_quita_a_las_claves_numericas()
    {
        Assert.Equal(["01", "02", "03"], De(CatalogoSat.FormaPago).Claves.Select(c => c.Clave));
        Assert.Equal("601", De(CatalogoSat.RegimenFiscal).Claves[0].Clave);
        Assert.Equal(["01010101", "10101500", "10101501", "10101502"],
            De(CatalogoSat.ClaveProdServ).Claves.Select(c => c.Clave));
        Assert.Equal("01", De(CatalogoSat.TipoRelacion).Claves[0].Clave);
        Assert.Equal("001", De(CatalogoSat.Impuesto).Claves[0].Clave);
        Assert.Equal("01", De(CatalogoSat.Exportacion).Claves[0].Clave);
        // Las unidades numéricas no llevan ceros: "18" es la clave del SAT.
        Assert.Equal("18", De(CatalogoSat.ClaveUnidad).Claves[0].Clave);
    }

    [Fact]
    public void Lee_descripcion_vigencia_y_si_o_no_como_true_o_false()
    {
        var regimen = Clave(CatalogoSat.RegimenFiscal, "601");

        Assert.Equal("General de Ley Personas Morales", regimen.Descripcion);
        Assert.Equal(new DateOnly(2022, 1, 1), regimen.VigenteDesde);
        Assert.Null(regimen.VigenteHasta);
        Assert.Equal(new Dictionary<string, string> { ["fisica"] = "false", ["moral"] = "true" }, regimen.Atributos);
        Assert.Equal("true", Clave(CatalogoSat.RegimenFiscal, "626").Atributos["fisica"]);
    }

    [Fact]
    public void Lee_la_segunda_fila_de_encabezados_del_uso_del_cfdi()
    {
        var uso = Clave(CatalogoSat.UsoCfdi, "G01");

        Assert.Equal("true", uso.Atributos["fisica"]);
        Assert.Equal("true", uso.Atributos["moral"]);
        Assert.Equal("601,603,606,612,620,621,622,623,624,625,626", uso.Atributos["regimenesReceptor"]);
    }

    [Fact]
    public void Une_las_partes_del_codigo_postal_con_el_nombre_de_su_estado()
    {
        var codigos = De(CatalogoSat.CodigoPostal).Claves;
        var centro = Clave(CatalogoSat.CodigoPostal, "20000");
        var frontera = Clave(CatalogoSat.CodigoPostal, "21000");

        Assert.Equal(["20000", "20001", "20002", "20003", "21000", "64280", "64281"], codigos.Select(c => c.Clave));
        Assert.Equal("Aguascalientes", centro.Descripcion);
        Assert.Equal(new DateOnly(2019, 1, 7), centro.VigenteDesde);
        Assert.Equal(new Dictionary<string, string>
        {
            ["estado"] = "AGU",
            ["municipio"] = "001",
            ["localidad"] = "01",
            ["estimuloFranjaFronteriza"] = "0",
            ["husoHorario"] = "Tiempo del Centro",
            ["veranoDiferencia"] = "-6",
            ["inviernoDiferencia"] = "-6",
        }, centro.Atributos);
        Assert.Equal("Baja California", frontera.Descripcion);
        Assert.Equal("1", frontera.Atributos["estimuloFranjaFronteriza"]);
        Assert.Equal(("Marzo", "Segundo domingo", "02:00", "-7"),
            (frontera.Atributos["veranoMes"], frontera.Atributos["veranoDia"], frontera.Atributos["veranoHora"],
                frontera.Atributos["veranoDiferencia"]));
        Assert.Equal(("Noviembre", "Primer domingo", "02:00", "-8"),
            (frontera.Atributos["inviernoMes"], frontera.Atributos["inviernoDia"], frontera.Atributos["inviernoHora"],
                frontera.Atributos["inviernoDiferencia"]));
        Assert.Equal("Nuevo León", Clave(CatalogoSat.CodigoPostal, "64280").Descripcion);
    }

    [Fact]
    public void Busca_tambien_por_las_palabras_similares_de_los_productos()
    {
        var clave = Clave(CatalogoSat.ClaveProdServ, "01010101");

        Assert.Equal("01010101 no existe en el catalogo publico en general", clave.Busqueda);
        Assert.Equal("Público en general", clave.Atributos["palabrasSimilares"]);
        Assert.Equal("Opcional", clave.Atributos["incluirIva"]);
        Assert.Equal("Opcional", clave.Atributos["incluirIeps"]);
        Assert.Equal("0", clave.Atributos["estimuloFranjaFronteriza"]);
        Assert.False(clave.Atributos.ContainsKey("complemento"));
    }

    [Fact]
    public void La_unidad_se_describe_con_su_nombre()
    {
        var kilo = Clave(CatalogoSat.ClaveUnidad, "KGM");

        Assert.Equal("Kilogramo", kilo.Descripcion);
        Assert.Equal("kg", kilo.Atributos["simbolo"]);
        Assert.Equal("Una unidad de masa igual a mil gramos.", kilo.Atributos["descripcion"]);
        Assert.Empty(Clave(CatalogoSat.ClaveUnidad, "18").Atributos);
    }

    [Fact]
    public void Las_tasas_se_distinguen_por_impuesto_factor_y_uso()
    {
        var tasas = De(CatalogoSat.TasaOCuota).Claves;
        var iva16 = tasas.Single(t => t.Identidad == "IVA|Tasa|Fijo||0.160000|true|false");
        var retencion = tasas.Single(t => t.Identidad == "IVA|Tasa|Rango|0.000000|0.160000|false|true");
        var cuota = tasas.Single(t => t.Atributos["factor"] == "Cuota");

        Assert.Equal(19, tasas.Count);
        Assert.Equal(2, tasas.Count(t => t.Clave == "0.080000"));
        Assert.Equal("0.160000", iva16.Clave);
        Assert.Equal("IVA tasa 0.160000, traslado", iva16.Descripcion);
        Assert.Equal("IVA tasa de 0.000000 a 0.160000, retención", retencion.Descripcion);
        Assert.Equal(new Dictionary<string, string>
        {
            ["tipo"] = "Rango",
            ["minimo"] = "0.000000",
            ["maximo"] = "0.160000",
            ["impuesto"] = "IVA",
            ["factor"] = "Tasa",
            ["traslado"] = "false",
            ["retencion"] = "true",
        }, retencion.Atributos);
        Assert.False(iva16.Atributos.ContainsKey("minimo"));
        Assert.Equal("72.160500", cuota.Clave);
        Assert.Equal("IEPS cuota de 0.000000 a 72.160500, traslado y retención", cuota.Descripcion);
        Assert.Equal(new DateOnly(2026, 1, 1), cuota.VigenteDesde);
    }

    [Fact]
    public void Los_estados_se_distinguen_por_pais_y_el_tipo_factor_se_describe_con_su_clave()
    {
        var aguascalientes = Clave(CatalogoSat.Estado, "AGU");
        var tasa = Clave(CatalogoSat.TipoFactor, "Tasa");

        Assert.Equal("MEX|AGU", aguascalientes.Identidad);
        Assert.Equal("MEX", aguascalientes.Atributos["pais"]);
        Assert.Equal("Tasa", tasa.Descripcion);
        Assert.Equal("Tasa", tasa.Identidad);
    }

    [Fact]
    public void Lee_los_atributos_de_moneda_impuesto_forma_de_pago_y_comprobante()
    {
        Assert.Equal(new Dictionary<string, string> { ["decimales"] = "2", ["porcentajeVariacion"] = "5" },
            Clave(CatalogoSat.Moneda, "AED").Atributos);
        Assert.Equal(new Dictionary<string, string> { ["retencion"] = "true", ["traslado"] = "false", ["ambito"] = "Federal" },
            Clave(CatalogoSat.Impuesto, "001").Atributos);
        Assert.Equal("No", Clave(CatalogoSat.FormaPago, "01").Atributos["bancarizado"]);
        Assert.Equal("Sí", Clave(CatalogoSat.FormaPago, "02").Atributos["bancarizado"]);
        Assert.Equal("999999999999999999.999999", Clave(CatalogoSat.TipoDeComprobante, "I").Atributos["valorMaximo"]);
        Assert.Empty(Clave(CatalogoSat.MetodoPago, "PUE").Atributos);
    }

    [Fact]
    public void Solo_le_interesan_las_hojas_de_los_catalogos_de_la_V1()
    {
        Assert.True(InterpreteDeCatalogos.EsHojaDeInteres("c_FormaPago"));
        Assert.True(InterpreteDeCatalogos.EsHojaDeInteres("C_FORMAPAGO"));
        Assert.True(InterpreteDeCatalogos.EsHojaDeInteres("c_CodigoPostal_Parte_3"));
        Assert.False(InterpreteDeCatalogos.EsHojaDeInteres("c_Meses"));
        Assert.False(InterpreteDeCatalogos.EsHojaDeInteres("C_Colonia_1"));
        Assert.False(InterpreteDeCatalogos.EsHojaDeInteres("c_FormaPagoX"));
    }

    [Fact]
    public void Sin_una_hoja_explica_cual_falta()
    {
        var hojas = LibroEnMemoria.DelExtracto().Where(h => h.Nombre != "c_MetodoPago").ToList();

        var error = Assert.IsType<ErrorDeValidacion>(InterpreteDeCatalogos.Interpretar(hojas).Error);

        Assert.Equal(
            ["El archivo no tiene la hoja c_MetodoPago. ¿Es el catCFDI del Anexo 20 que publica el SAT?"],
            error.Errores["archivo"]);
    }

    [Theory]
    [InlineData("SinVersion", "La hoja c_MetodoPago no tiene el bloque de versión del SAT.")]
    [InlineData("SinVersionDeCatalogo", "Falta la versión del catálogo en la hoja c_MetodoPago, fila 3.")]
    [InlineData("SinEncabezados", "La hoja c_MetodoPago no tiene la fila de encabezados (c metodopago).")]
    [InlineData("Repetida", "La clave PUE aparece dos veces en c_MetodoPago (hoja c_MetodoPago, fila 7).")]
    [InlineData("SinDescripcion", "Falta descripcion en la hoja c_MetodoPago, fila 6.")]
    [InlineData("FechaInvalida", "\"pronto\" no es una fecha (hoja c_MetodoPago, fila 6).")]
    [InlineData("SinVigencia", "Falta la fecha de inicio de vigencia en la hoja c_MetodoPago, fila 6.")]
    public void Un_archivo_con_otra_forma_explica_que_hoja_y_fila_fallan(string caso, string mensaje)
    {
        object?[][] filas = caso switch
        {
            "SinVersion" => [["Catálogo"], ["c_MetodoPago", "Descripción"], ["PUE", "Una"]],
            "SinVersionDeCatalogo" => [["Catálogo"], ["Versión CFDI", "Otra"], [4.0d, 1.0d]],
            "SinEncabezados" => [.. Version(), ["Clave", "Descripción"], ["PUE", "Una"]],
            "Repetida" => [.. Version(), Encabezado(), ["PUE", "Una", Fecha()], ["PUE", "Otra", Fecha()]],
            "SinDescripcion" => [.. Version(), Encabezado(), ["PUE", null, Fecha()]],
            "FechaInvalida" => [.. Version(), Encabezado(), ["PUE", "Una", "pronto"]],
            "SinVigencia" => [.. Version(conVigencia: false), Encabezado(), ["PUE", "Una"]],
            _ => throw new ArgumentOutOfRangeException(nameof(caso)),
        };

        var error = Assert.IsType<ErrorDeValidacion>(InterpreteDeCatalogos.Interpretar(ConMetodoPago(filas)).Error);

        Assert.Equal([mensaje], error.Errores["archivo"]);
    }

    [Fact]
    public void Un_si_o_no_con_otro_valor_es_un_error_del_archivo()
    {
        var hojas = LibroEnMemoria.DelExtracto()
            .Select(h => h.Nombre != "c_RegimenFiscal"
                ? h
                : h with { Filas = [.. h.Filas.Take(6), [601.0d, "General", "Tal vez", "Sí", Fecha()]] })
            .ToList();

        var error = Assert.IsType<ErrorDeValidacion>(InterpreteDeCatalogos.Interpretar(hojas).Error);

        Assert.Equal(["Se esperaba Sí o No en fisica y llegó \"Tal vez\" (hoja c_RegimenFiscal, fila 7)."],
            error.Errores["archivo"]);
    }

    [Fact]
    public void Usa_la_vigencia_del_catalogo_si_la_fila_no_trae_la_suya_y_lee_fechas_escritas_como_texto()
    {
        var hojas = ConMetodoPago(
            [.. Version(), Encabezado(), ["PUE", "Una", null], ["PPD", "Otra", "15/03/2024", "31/12/2030"], ["PIP", "Más", "2025-01-02"]]);

        var claves = InterpreteDeCatalogos.Interpretar(hojas).Valor.Single(c => c.Catalogo == CatalogoSat.MetodoPago).Claves;

        Assert.Equal(new DateOnly(2022, 1, 1), claves[0].VigenteDesde);
        Assert.Equal((new DateOnly(2024, 3, 15), new DateOnly(2030, 12, 31)), (claves[1].VigenteDesde, claves[1].VigenteHasta!.Value));
        Assert.Equal(new DateOnly(2025, 1, 2), claves[2].VigenteDesde);
    }

    [Fact]
    public void Ignora_filas_vacias_avisos_de_continuacion_y_filas_sin_clave()
    {
        var hojas = ConMetodoPago(
            [.. Version(), Encabezado(), [], [null, "Sin clave"], ["  "], ["Continúa en c_MetodoPago_2"], ["PUE", "Una", Fecha()]]);

        var claves = InterpreteDeCatalogos.Interpretar(hojas).Valor.Single(c => c.Catalogo == CatalogoSat.MetodoPago).Claves;

        Assert.Equal(["PUE"], claves.Select(c => c.Clave));
    }

    [Fact]
    public void El_bloque_de_version_puede_empezar_en_otra_columna_y_traer_menos_valores()
    {
        var hojas = ConMetodoPago(
        [
            ["Catálogo de Método de Pago."],
            [null, "Versión CFDI", "Versión catálogo", "Revisión catálogo", "Fecha publicación de catálogo"],
            [null, 4.0d, 2.0d],
            Encabezado(),
            ["PUE", "Una", Fecha()],
        ]);

        var leido = InterpreteDeCatalogos.Interpretar(hojas).Valor.Single(c => c.Catalogo == CatalogoSat.MetodoPago);

        Assert.Equal(new VersionDelSat("2", "0", null, null), leido.Version);
        Assert.Equal(["PUE"], leido.Claves.Select(c => c.Clave));
    }

    [Fact]
    public void Una_hoja_que_termina_en_el_bloque_de_version_o_en_los_encabezados_no_falla()
    {
        var sinValores = ConMetodoPago([["Catálogo"], ["Versión CFDI", "Versión catálogo"]]);
        var sinDatos = ConMetodoPago([.. Version(), Encabezado()]);

        var error = Assert.IsType<ErrorDeValidacion>(InterpreteDeCatalogos.Interpretar(sinValores).Error);
        var vacio = InterpreteDeCatalogos.Interpretar(sinDatos).Valor.Single(c => c.Catalogo == CatalogoSat.MetodoPago);

        Assert.Equal(["La hoja c_MetodoPago no tiene el bloque de versión del SAT."], error.Errores["archivo"]);
        Assert.Empty(vacio.Claves);
    }

    private static DateTime Fecha() => new(2022, 1, 1);

    private static object?[][] Version(bool conVigencia = true) =>
    [
        ["Catálogo de Método de Pago."],
        ["Versión CFDI", "Versión catálogo", "Revisión catálogo", "Fecha publicación de catálogo", "Fecha  inicio de vigencia del catálogo"],
        [4.0d, 1.0d, 0.0d, 0.0d, conVigencia ? Fecha() : null],
        [],
    ];

    private static object?[] Encabezado() => ["c_MetodoPago", "Descripción", "Fecha inicio de vigencia", "Fecha fin de vigencia"];

    private static List<HojaDeCalculo> ConMetodoPago(object?[][] filas) =>
        LibroEnMemoria.DelExtracto().Select(h => h.Nombre == "c_MetodoPago" ? new HojaDeCalculo(h.Nombre, filas) : h).ToList();
}
