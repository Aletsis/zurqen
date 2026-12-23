using Zurqen.Compartido.Dominio;
using Zurqen.Facturacion.Dominio.Facturas;

namespace Zurqen.Facturacion.Tests.Dominio;

/// <summary>RF-FAC-01: uso, método y forma de pago, y observaciones, como se capturan.</summary>
public sealed class CondicionesDeFacturaTests
{
    private static IReadOnlyDictionary<string, string[]> Errores(
        string? uso = "G03", string? metodo = "PUE", string? forma = "03", string? observaciones = null) =>
        Assert.IsType<ErrorDeValidacion>(CondicionesDeFactura.Crear(uso, metodo, forma, observaciones).Error).Errores;

    [Fact]
    public void Se_guardan_sin_espacios_y_en_mayusculas()
    {
        var condiciones = CondicionesDeFactura.Crear(" g03 ", " ppd ", " 99 ", "  Pagar en caja  ").Valor;

        Assert.Equal(
            ("G03", "PPD", "99", "Pagar en caja"),
            (condiciones.UsoCfdi, condiciones.MetodoPago, condiciones.FormaPago, condiciones.Observaciones));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    public void Las_observaciones_son_opcionales(string? texto) =>
        Assert.Null(CondicionesDeFactura.Crear("G03", "PUE", "03", texto).Valor.Observaciones);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("PUD")]
    public void El_metodo_es_PUE_o_PPD(string? metodo) =>
        Assert.Equal(
            ["Elige el método de pago: PUE (de contado) o PPD (a crédito)."], Errores(metodo: metodo)["metodoPago"]);

    [Theory]
    [InlineData(null)]
    [InlineData("3")]
    [InlineData("0A")]
    [InlineData("003")]
    public void La_forma_son_dos_digitos(string? forma) =>
        Assert.Equal(
            ["Elige la forma de pago del catálogo del SAT, por ejemplo 03."], Errores(forma: forma)["formaPago"]);

    [Fact]
    public void Las_observaciones_admiten_hasta_1000_caracteres()
    {
        Assert.Equal(1000, CondicionesDeFactura.Crear("G03", "PUE", "03", new string('a', 1000)).Valor.Observaciones!.Length);
        Assert.Equal(
            ["Las observaciones admiten hasta 1000 caracteres."],
            Errores(observaciones: new string('a', 1001))["observaciones"]);
    }

    [Fact]
    public void Los_errores_salen_todos_juntos() =>
        Assert.Equal(["formaPago", "metodoPago", "usoCfdi"], Errores("CP01", null, null).Keys.Order());
}
