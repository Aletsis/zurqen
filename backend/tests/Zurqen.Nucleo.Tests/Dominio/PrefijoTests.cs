using Zurqen.Nucleo.Dominio.Comun;
using Zurqen.Nucleo.Dominio.Series;

namespace Zurqen.Nucleo.Tests.Dominio;

public sealed class PrefijoTests
{
    [Theory]
    [InlineData("cot", "COT")]
    [InlineData("  a ", "A")]
    [InlineData("ABCDEFGHIJKLMNOPQRSTUVWXY", "ABCDEFGHIJKLMNOPQRSTUVWXY")]
    public void Normaliza_a_mayusculas_sin_espacios(string texto, string esperado)
    {
        Assert.Equal(esperado, Prefijo.Crear(texto).Valor.Valor);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("ABCDEFGHIJKLMNOPQRSTUVWXYZ")]
    [InlineData("A|B")]
    public void Rechaza_prefijos_invalidos(string? texto)
    {
        var error = Assert.IsType<ErrorDeValidacion>(Prefijo.Crear(texto).Error);
        Assert.Contains("prefijo", error.Errores.Keys);
    }

    [Fact]
    public void Dos_prefijos_con_el_mismo_texto_son_iguales()
    {
        Assert.Equal(Prefijo.Crear("a").Valor, Prefijo.Crear("A ").Valor);
    }
}
