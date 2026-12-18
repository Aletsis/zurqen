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
}
