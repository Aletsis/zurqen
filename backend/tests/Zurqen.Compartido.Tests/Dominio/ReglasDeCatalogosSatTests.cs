using Zurqen.Compartido.Dominio;
using Zurqen.Compartido.Dominio.CatalogosSat;

namespace Zurqen.Compartido.Tests.Dominio;

/// <summary>RF-NUC-06, RF-NUC-14 y RF-COM-01: lo que la empresa, las sucursales y los clientes revisan igual.</summary>
public sealed class ReglasDeCatalogosSatTests
{
    private static Rfc Moral => Rfc.Crear("ABC010101AB1").Valor;

    private static Rfc Fisica => Rfc.Crear("ABCD010101AB1").Valor;

    private static ClaveSat Clave(string clave, string descripcion, params (string, string)[] atributos) =>
        new(clave, descripcion, new DateOnly(2022, 1, 1), null, atributos.ToDictionary(a => a.Item1, a => a.Item2));

    [Fact]
    public void Una_clave_aplica_segun_el_tipo_de_persona_del_rfc()
    {
        var soloMoral = Clave("601", "General", ("fisica", "false"), ("moral", "true"));
        var soloFisica = Clave("612", "Actividades", ("fisica", "true"), ("moral", "false"));

        Assert.Equal((true, false), (soloMoral.AplicaA(Moral), soloMoral.AplicaA(Fisica)));
        Assert.Equal((false, true), (soloFisica.AplicaA(Moral), soloFisica.AplicaA(Fisica)));
        Assert.False(Clave("PUE", "Sin atributos").AplicaA(Moral));
    }

    [Theory]
    [InlineData("601", true)]
    [InlineData("", false)]
    [InlineData("60", false)]
    [InlineData("6011", false)]
    [InlineData("60a", false)]
    public void El_regimen_son_tres_digitos(string regimen, bool valido)
    {
        var error = ReglasDeRegimenFiscal.RevisarForma(regimen);

        Assert.Equal(
            valido ? null : "El régimen fiscal es la clave de 3 dígitos del catálogo del SAT, por ejemplo 601.",
            error?.Errores["regimenFiscal"].Single());
    }

    [Fact]
    public void El_regimen_debe_estar_vigente_y_aplicar_a_la_persona()
    {
        var regimen = Clave("601", "General de Ley", ("moral", "true"), ("fisica", "false"));

        Assert.Null(ReglasDeRegimenFiscal.RevisarEnCatalogo("601", Moral, regimen));
        Assert.Equal(
            ["El régimen fiscal 601 no está vigente en el catálogo del SAT."],
            ReglasDeRegimenFiscal.RevisarEnCatalogo("601", Moral, null)!.Errores["regimenFiscal"]);
        Assert.Equal(
            ["El régimen 601 (General de Ley) no aplica a una persona física, que es lo que indica el RFC."],
            ReglasDeRegimenFiscal.RevisarEnCatalogo("601", Fisica, regimen)!.Errores["regimenFiscal"]);
        Assert.Equal(
            ["El régimen 612 (Actividades) no aplica a una persona moral, que es lo que indica el RFC."],
            ReglasDeRegimenFiscal.RevisarEnCatalogo("612", Moral, Clave("612", "Actividades", ("fisica", "true")))!
                .Errores["regimenFiscal"]);
    }

    [Theory]
    [InlineData("64000", true)]
    [InlineData("6400", false)]
    [InlineData("640000", false)]
    [InlineData("6400a", false)]
    public void El_codigo_postal_son_cinco_digitos(string codigoPostal, bool valido) =>
        Assert.Equal(
            valido ? null : "El código postal debe tener 5 dígitos.",
            ReglasDeCodigoPostal.RevisarForma(codigoPostal)?.Errores["codigoPostal"].Single());

    [Fact]
    public void El_codigo_postal_debe_estar_vigente()
    {
        Assert.Null(ReglasDeCodigoPostal.RevisarVigencia("64000", Clave("64000", "Nuevo León")));
        Assert.Equal(
            ["El código postal 99999 no está vigente en el catálogo del SAT."],
            ReglasDeCodigoPostal.RevisarVigencia("99999", null)!.Errores["codigoPostal"]);
    }

    [Theory]
    [InlineData("G03", null)]
    [InlineData("CN01", "El uso CN01 es solo para recibos de nómina. Elige el que pide el cliente.")]
    [InlineData("CP01", "El uso CP01 es solo para recibos de pago. Elige el que pide el cliente.")]
    [InlineData("G0", "El uso de CFDI es la clave del catálogo del SAT, por ejemplo G03.")]
    [InlineData("G0301", "El uso de CFDI es la clave del catálogo del SAT, por ejemplo G03.")]
    [InlineData("G-3", "El uso de CFDI es la clave del catálogo del SAT, por ejemplo G03.")]
    public void El_uso_es_una_clave_de_factura(string uso, string? mensaje) =>
        Assert.Equal(mensaje, ReglasDeUsoDeCfdi.RevisarForma(uso)?.Errores["usoCfdi"].Single());

    [Fact]
    public void RF_FIS_04_el_uso_aplica_a_la_persona_y_a_su_regimen()
    {
        var uso = Clave("D01", "Honorarios médicos", ("fisica", "true"), ("moral", "false"), ("regimenesReceptor", "605,612"));
        string? Revisar(Rfc rfc, string? regimen, ClaveSat? enCatalogo) =>
            ReglasDeUsoDeCfdi
                .RevisarEnCatalogo("D01", rfc, regimen is null ? null : Clave(regimen, "Régimen"), enCatalogo)?.Errores["usoCfdi"].Single();

        Assert.Null(Revisar(Fisica, "605", uso));
        Assert.Null(Revisar(Fisica, "612", uso));
        Assert.Null(Revisar(Fisica, null, uso));
        Assert.Equal("El uso de CFDI D01 no está vigente en el catálogo del SAT.", Revisar(Fisica, "612", null));
        Assert.Equal(
            "El uso D01 (Honorarios médicos) no aplica a una persona moral, que es lo que indica el RFC.",
            Revisar(Moral, "612", uso));
        Assert.Equal(
            "El uso D01 (Honorarios médicos) no aplica a una persona física, que es lo que indica el RFC.",
            Revisar(Fisica, "612", Clave("D01", "Honorarios médicos", ("moral", "true"))));
        Assert.Equal(
            "El uso D01 (Honorarios médicos) no se admite con el régimen fiscal 626. Elige otro uso.",
            Revisar(Fisica, "626", uso));
        Assert.NotNull(Revisar(Fisica, "612", Clave("D01", "Sin regímenes", ("fisica", "true"))));
    }
}
