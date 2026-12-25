using Zurqen.Compartido.Dominio;
using Zurqen.Compartido.Dominio.CatalogosSat;
using Zurqen.Nucleo.Dominio.Empresas;
using Zurqen.Nucleo.Tests.Soporte;

namespace Zurqen.Nucleo.Tests.Dominio;

/// <summary>RF-NUC-06: los datos fiscales de la empresa.</summary>
public sealed class EmpresaTests
{
    private static IReadOnlyDictionary<string, string[]> Errores(Resultado resultado) =>
        Assert.IsType<ErrorDeValidacion>(resultado.Error).Errores;

    private static DatosFiscales Datos(
        string rfc = "ABC010101AB1", string razon = "ABC", string regimen = "601", string cp = "64000") =>
        DatosFiscales.Crear(rfc, razon, regimen, Crear.Capturada(cp), Claves.CodigoPostal(cp)).Valor;

    [Fact]
    public void Una_empresa_valida_se_guarda_limpia()
    {
        var empresa = Empresa.Crear(" abc010101ab1 ", "  ABC SA DE CV ", " 601 ", " 64000 ").Valor;

        Assert.Equal("ABC010101AB1", empresa.Rfc.Valor);
        Assert.Equal("ABC SA DE CV", empresa.RazonSocial);
        Assert.Equal("601", empresa.RegimenFiscal);
        Assert.Equal("64000", empresa.CodigoPostal);
        Assert.Null(empresa.Domicilio);
        Assert.Null(empresa.Logotipo);
    }

    [Fact]
    public void La_razon_social_va_en_el_CFDI_y_no_admite_la_barra() =>
        Assert.Equal(
            ["El SAT no admite el carácter | en las facturas. Quítalo."],
            Errores(Empresa.Crear("ABC010101AB1", "ABC | SA", "601", "64000"))["razonSocial"]);

    [Fact]
    public void Todos_los_datos_invalidos_se_informan_a_la_vez()
    {
        var errores = Errores(Empresa.Crear("ABC", " ", "6O1", "6400"));

        Assert.Equal(["El RFC debe tener 12 caracteres (persona moral) o 13 (persona física)."], errores["rfc"]);
        Assert.Equal(["La razón social es obligatoria y admite hasta 300 caracteres."], errores["razonSocial"]);
        Assert.Equal(
            ["El régimen fiscal es la clave de 3 dígitos del catálogo del SAT, por ejemplo 601."],
            errores["regimenFiscal"]);
        Assert.Equal(["El código postal debe tener 5 dígitos."], errores["codigoPostal"]);
    }

    [Theory]
    [InlineData(null, null, null, null)]
    [InlineData("ABC010101AB12X", "ABC", "6010", "640000")]
    [InlineData("ABC010101AB1", "ABC", "60", "6400A")]
    public void Datos_ausentes_o_de_otro_largo_se_rechazan(string? rfc, string? razon, string? regimen, string? cp)
    {
        var errores = Errores(Empresa.Crear(rfc, razon, regimen, cp));

        Assert.Contains("regimenFiscal", errores.Keys);
        Assert.Contains("codigoPostal", errores.Keys);
        Assert.Equal(razon is null, errores.ContainsKey("razonSocial"));
        Assert.Equal(rfc != "ABC010101AB1", errores.ContainsKey("rfc"));
    }

    [Theory]
    [InlineData("XAXX010101000")]
    [InlineData("XEXX010101000")]
    public void Una_empresa_no_usa_un_RFC_generico(string rfc)
    {
        var errores = Errores(Empresa.Crear(rfc, "ABC", "616", "64000"));

        Assert.Equal(["Los RFC genéricos son para clientes; escribe el RFC de la empresa."], errores["rfc"]);
        Assert.Single(errores);
    }

    [Fact]
    public void La_razon_social_admite_hasta_300_caracteres()
    {
        Assert.True(Empresa.Crear("ABC010101AB1", new string('a', 300), "601", "64000").EsExito);
        Assert.Equal(
            ["razonSocial"], Errores(Empresa.Crear("ABC010101AB1", new string('a', 301), "601", "64000")).Keys);
    }

    [Fact]
    public void Cambiar_los_datos_fiscales_los_reemplaza_todos()
    {
        var empresa = Crear.Empresa();

        var cambio = empresa.ActualizarDatosFiscales(
            Datos("XYZW850630AB1", "ANA LÓPEZ PAZ", "612", "06600"), Claves.Regimen612);

        Assert.True(cambio.Valor);
        Assert.Equal(
            ("XYZW850630AB1", "ANA LÓPEZ PAZ", "612", "06600"),
            (empresa.Rfc.Valor, empresa.RazonSocial, empresa.RegimenFiscal, empresa.CodigoPostal));
        Assert.Equal(Crear.Direccion("06600"), empresa.Domicilio);
    }

    [Fact]
    public void RF_FIS_03_la_marca_sin_retencion_solo_es_de_una_persona_fisica_en_RESICO()
    {
        var empresa = Crear.Empresa();
        var fisica = Datos("XYZW850630AB1", regimen: "626") with { SinRetencionDeIsr = true };

        Assert.True(empresa.ActualizarDatosFiscales(fisica, Claves.Regimen626).Valor);
        Assert.True(empresa.SinRetencionDeIsr);
        Assert.False(empresa.ActualizarDatosFiscales(fisica, Claves.Regimen626).Valor);

        // Al cambiar de régimen se pierde, y no regresa sola.
        empresa.ActualizarDatosFiscales(
            Datos("XYZW850630AB1", regimen: "612") with { SinRetencionDeIsr = true }, Claves.Regimen612);
        Assert.False(empresa.SinRetencionDeIsr);

        empresa.ActualizarDatosFiscales(Datos(regimen: "626") with { SinRetencionDeIsr = true }, Claves.Regimen626);
        Assert.False(empresa.SinRetencionDeIsr);
    }

    [Fact]
    public void Completar_o_cambiar_solo_el_domicilio_es_un_cambio()
    {
        var empresa = Crear.Empresa();
        var otraCalle = DatosFiscales.Crear(
            "ABC010101AB1", "ABC SA DE CV", "601", Crear.Capturada() with { Calle = "Hidalgo" },
            Claves.CodigoPostal("64000")).Valor;

        Assert.True(empresa.ActualizarDatosFiscales(Datos(razon: "ABC SA DE CV"), Claves.Regimen601).Valor);
        Assert.True(empresa.ActualizarDatosFiscales(otraCalle, Claves.Regimen601).Valor);

        Assert.Equal("Hidalgo", empresa.Domicilio!.Calle);
    }

    [Fact]
    public void Los_errores_del_domicilio_salen_con_los_demas_dentro_de_domicilio()
    {
        var sinNada = Errores(DatosFiscales.Crear("ABC", "ABC", "601", null, null));
        var sinVigencia = Errores(DatosFiscales.Crear("ABC010101AB1", "ABC", "601", Crear.Capturada("99999"), null));

        Assert.Equal(
            ["rfc", "domicilio.calle", "domicilio.numeroExterior", "domicilio.colonia", "domicilio.codigoPostal",
                "domicilio.municipio"],
            sinNada.Keys);
        Assert.Equal(
            ["El código postal 99999 no está vigente en el catálogo del SAT."],
            Assert.Single(sinVigencia, e => e.Key == "domicilio.codigoPostal").Value);
    }

    [Fact]
    public void Con_los_mismos_datos_no_hay_cambio()
    {
        var empresa = Crear.Empresa();
        empresa.ActualizarDatosFiscales(Datos(razon: "ABC SA DE CV"), Claves.Regimen601);

        var cambio = empresa.ActualizarDatosFiscales(Datos(razon: "ABC SA DE CV"), Claves.Regimen601);

        Assert.False(cambio.Valor);
    }

    [Fact]
    public void Un_regimen_que_no_esta_vigente_no_cambia_nada()
    {
        var empresa = Crear.Empresa();

        var errores = Errores(empresa.ActualizarDatosFiscales(Datos(regimen: "609"), null));

        Assert.Equal(["El régimen fiscal 609 no está vigente en el catálogo del SAT."], errores["regimenFiscal"]);
        Assert.Equal(("ABC SA DE CV", "601"), (empresa.RazonSocial, empresa.RegimenFiscal));
    }

    [Fact]
    public void El_regimen_debe_aplicar_al_tipo_de_persona_del_RFC()
    {
        var empresa = Crear.Empresa();

        var fisicaConMoral = Errores(empresa.ActualizarDatosFiscales(
            Datos("XYZW850630AB1"), Claves.Regimen601));
        var moralConFisica = Errores(empresa.ActualizarDatosFiscales(
            Datos(regimen: "612"), Claves.Regimen612));

        Assert.Equal(
            ["El régimen 601 (General de Ley Personas Morales) no aplica a una persona física, que es lo que indica el RFC."],
            Assert.Single(fisicaConMoral).Value);
        Assert.Equal(
            ["El régimen 612 (Personas Físicas con Actividades Empresariales y Profesionales) no aplica a una persona "
                + "moral, que es lo que indica el RFC."],
            Assert.Single(moralConFisica).Value);
        Assert.Equal("ABC010101AB1", empresa.Rfc.Valor);
    }

    [Fact]
    public void Un_regimen_de_ambos_tipos_de_persona_sirve_a_los_dos()
    {
        Assert.Null(Datos(regimen: "626").RevisarEnCatalogos(Claves.Regimen626));
        Assert.Null(Datos("XYZW850630AB1", regimen: "626")
            .RevisarEnCatalogos(Claves.Regimen626));
    }

    [Fact]
    public void Cambiar_el_logotipo_regresa_el_anterior()
    {
        var empresa = Crear.Empresa();
        var primero = Logotipo.Crear(Imagenes.Png).Valor;
        var segundo = Logotipo.Crear(Imagenes.Jpeg).Valor;

        Assert.Null(empresa.CambiarLogotipo(primero));
        Assert.Same(primero, empresa.CambiarLogotipo(segundo));
        Assert.Same(segundo, empresa.Logotipo);
    }
}
