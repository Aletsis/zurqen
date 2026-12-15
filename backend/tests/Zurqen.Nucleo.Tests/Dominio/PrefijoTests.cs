using Zurqen.Compartido.Dominio;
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
    public void Rechaza_prefijos_vacios_o_largos(string? texto)
    {
        var error = Assert.IsType<ErrorDeValidacion>(Prefijo.Crear(texto).Error);
        Assert.Equal(["El prefijo es obligatorio y admite hasta 25 caracteres."], error.Errores["prefijo"]);
    }

    [Fact]
    public void Rechaza_la_barra_vertical_que_separa_campos_en_la_cadena_original_del_CFDI()
    {
        var error = Assert.IsType<ErrorDeValidacion>(Prefijo.Crear("A|B").Error);
        Assert.Equal(["El prefijo no puede contener el carácter |."], error.Errores["prefijo"]);
    }

    [Fact]
    public void Se_muestra_como_su_valor()
    {
        Assert.Equal("COT", Prefijo.Crear("cot").Valor.ToString());
    }

    [Fact]
    public void Dos_prefijos_con_el_mismo_texto_son_iguales()
    {
        Assert.Equal(Prefijo.Crear("a").Valor, Prefijo.Crear("A ").Valor);
    }
}
