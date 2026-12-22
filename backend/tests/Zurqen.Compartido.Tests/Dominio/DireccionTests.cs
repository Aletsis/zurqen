using Zurqen.Compartido.Dominio;
using Zurqen.Compartido.Dominio.CatalogosSat;

namespace Zurqen.Compartido.Tests.Dominio;

/// <summary>RF-COM-01 y RF-COM-07: una dirección en México, con el estado de su código postal.</summary>
public sealed class DireccionTests
{
    private static readonly ClaveSat Monterrey =
        new("64000", "Nuevo León", new DateOnly(2022, 1, 1), null, new Dictionary<string, string>());

    private static DireccionCapturada Capturada(
        string? calle = "Av. Constitución",
        string? exterior = "100",
        string? interior = null,
        string? colonia = "Centro",
        string? cp = "64000",
        string? municipio = "Monterrey") =>
        new(calle, exterior, interior, colonia, cp, municipio);

    private static string ErrorUnico(Error? error, string campo)
    {
        var invalido = Assert.IsType<ErrorDeValidacion>(error);
        Assert.Equal([campo], invalido.Errores.Keys);
        return Assert.Single(invalido.Errores[campo]);
    }

    [Fact]
    public void Se_limpia_y_el_estado_sale_del_codigo_postal()
    {
        var direccion = Direccion.Crear(Capturada(" Av. Juárez ", " S/N ", " 4B ", " Obispado ", " 64000 ", " Monterrey "), Monterrey)
            .Valor;

        Assert.Equal(
            Direccion.Reconstituir("Av. Juárez", "S/N", "4B", "Obispado", "64000", "Monterrey", "Nuevo León"),
            direccion);
        Assert.Null(Direccion.Crear(Capturada(interior: "  "), Monterrey).Valor.NumeroInterior);
    }

    [Fact]
    public void Lo_obligatorio_falta_junto_y_por_campo()
    {
        var error = Assert.IsType<ErrorDeValidacion>(
            Direccion.Crear(new DireccionCapturada(null, " ", null, "", null, null), Monterrey).Error);

        Assert.Equal(["calle", "numeroExterior", "colonia", "codigoPostal", "municipio"], error.Errores.Keys);
        Assert.Equal(["La calle es obligatoria y admite hasta 100 caracteres."], error.Errores["calle"]);
        Assert.Equal(
            ["El número exterior es obligatorio y admite hasta 55 caracteres. Si no tiene, escribe S/N."],
            error.Errores["numeroExterior"]);
        Assert.Equal(["La colonia es obligatoria y admite hasta 120 caracteres."], error.Errores["colonia"]);
        Assert.Equal(["El código postal debe tener 5 dígitos."], error.Errores["codigoPostal"]);
        Assert.Equal(["El municipio o alcaldía es obligatorio y admite hasta 120 caracteres."], error.Errores["municipio"]);
    }

    [Theory]
    [InlineData("calle", 100)]
    [InlineData("numeroExterior", 55)]
    [InlineData("numeroInterior", 55)]
    [InlineData("colonia", 120)]
    [InlineData("municipio", 120)]
    public void Cada_campo_admite_hasta_su_limite(string campo, int limite)
    {
        DireccionCapturada Con(int largo)
        {
            var texto = new string('a', largo);
            return campo switch
            {
                "calle" => Capturada(calle: texto),
                "numeroExterior" => Capturada(exterior: texto),
                "numeroInterior" => Capturada(interior: texto),
                "colonia" => Capturada(colonia: texto),
                _ => Capturada(municipio: texto),
            };
        }

        Assert.True(Direccion.Crear(Con(limite), Monterrey).EsExito);
        Assert.Contains($"hasta {limite} caracteres", ErrorUnico(Direccion.Crear(Con(limite + 1), Monterrey).Error, campo));
    }

    [Fact]
    public void El_numero_interior_es_opcional() =>
        Assert.Equal(
            "El número interior admite hasta 55 caracteres.",
            ErrorUnico(Direccion.Crear(Capturada(interior: new string('a', 56)), Monterrey).Error, "numeroInterior"));

    [Fact]
    public void El_codigo_postal_debe_estar_vigente() =>
        Assert.Equal(
            "El código postal 64000 no está vigente en el catálogo del SAT.",
            ErrorUnico(Direccion.Crear(Capturada(), null).Error, "codigoPostal"));

    [Theory]
    [InlineData(null, null, null, null, "64000", null, true)]
    [InlineData(" ", "", "  ", null, null, " ", true)]
    [InlineData("Juárez", null, null, null, "64000", null, false)]
    [InlineData(null, "10", null, null, null, null, false)]
    [InlineData(null, null, "4B", null, null, null, false)]
    [InlineData(null, null, null, "Centro", null, null, false)]
    [InlineData(null, null, null, null, null, "Monterrey", false)]
    public void Sabe_si_solo_trae_el_codigo_postal(
        string? calle, string? exterior, string? interior, string? colonia, string? cp, string? municipio, bool solo) =>
        Assert.Equal(solo, new DireccionCapturada(calle, exterior, interior, colonia, cp, municipio).SoloCodigoPostal);
}
