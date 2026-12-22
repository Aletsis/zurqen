using System.Globalization;
using Zurqen.Compartido.Dominio;

namespace Zurqen.Compartido.Tests.Dominio;

/// <summary>Los montos viajan en JSON como texto.</summary>
public sealed class MontoEnTextoTests
{
    [Theory]
    [InlineData("1234.50", "1234.50")]
    [InlineData(" 1,234.5 ", "1234.5")]
    [InlineData("1,234,567", "1234567")]
    [InlineData("12", "12")]
    [InlineData("0", "0")]
    [InlineData("0.000001", "0.000001")]
    [InlineData("0000000000001.5", "1.5")]
    [InlineData("999999999999.999999", "999999999999.999999")]
    public void Lee_montos_con_o_sin_comas_de_miles(string texto, string esperado) =>
        Assert.Equal(decimal.Parse(esperado, CultureInfo.InvariantCulture), MontoEnTexto.Leer(texto, 12, 6));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("-1")]
    [InlineData("$5")]
    [InlineData("1,5")]
    [InlineData("1234,567")]
    [InlineData("1,2345")]
    [InlineData(",123")]
    [InlineData("1.")]
    [InlineData(".5")]
    [InlineData("1.2.3")]
    [InlineData("1e3")]
    [InlineData("1 000")]
    [InlineData("١٢")]
    [InlineData("1000000000000")]
    [InlineData("1.0000001")]
    public void Lo_que_no_es_un_monto_o_no_cabe_es_null(string? texto) => Assert.Null(MontoEnTexto.Leer(texto, 12, 6));

    [Theory]
    [InlineData("1234.500000", "1234.50")]
    [InlineData("1234", "1234.00")]
    [InlineData("0.123456", "0.123456")]
    [InlineData("1234567.891", "1234567.891")]
    public void Escribe_al_menos_dos_decimales_y_ninguna_coma(string monto, string esperado) =>
        Assert.Equal(esperado, MontoEnTexto.Escribir(decimal.Parse(monto, CultureInfo.InvariantCulture)));

    [Fact]
    public void No_depende_de_la_cultura_del_servidor()
    {
        var anterior = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
        try
        {
            Assert.Equal(1234.5m, MontoEnTexto.Leer("1,234.5", 12, 6));
            Assert.Equal("1234.50", MontoEnTexto.Escribir(1234.5m));
        }
        finally
        {
            CultureInfo.CurrentCulture = anterior;
        }
    }
}
