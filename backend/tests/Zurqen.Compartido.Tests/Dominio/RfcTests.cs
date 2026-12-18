using Zurqen.Compartido.Dominio;

namespace Zurqen.Compartido.Tests.Dominio;

/// <summary>RF-NUC-06 y RF-COM-01: formato del RFC.</summary>
public sealed class RfcTests
{
    private static string[] Errores(string? texto, string campo = "rfc") =>
        Assert.IsType<ErrorDeValidacion>(Rfc.Crear(texto, campo).Error).Errores[campo];

    [Theory]
    [InlineData("ABC010101AB1", true)]
    [InlineData("ABCD010101AB1", false)]
    [InlineData("Ñ&A991231000", true)]
    [InlineData("ÑAAA850630Z9A", false)]
    [InlineData("ABC000229AB1", true)]
    public void El_largo_dice_si_es_persona_moral_o_fisica(string texto, bool moral)
    {
        var rfc = Rfc.Crear(texto).Valor;

        Assert.Equal(texto, rfc.Valor);
        Assert.Equal(texto, rfc.ToString());
        Assert.Equal(moral, rfc.EsPersonaMoral);
        Assert.Equal(!moral, rfc.EsPersonaFisica);
        Assert.False(rfc.EsGenerico);
    }

    [Fact]
    public void Se_guarda_en_mayusculas_y_sin_espacios_en_los_extremos()
    {
        Assert.Equal(Rfc.Crear("ÑBC010101AB1").Valor, Rfc.Crear("  ñbc010101ab1 ").Valor);
    }

    [Theory]
    [InlineData("XAXX010101000")]
    [InlineData("XEXX010101000")]
    public void Reconoce_los_genericos(string texto)
    {
        var rfc = Rfc.Crear(texto).Valor;

        Assert.True(rfc.EsGenerico);
        Assert.True(rfc.EsPersonaFisica);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("ABC010101AB")]
    [InlineData("ABCDE010101AB1")]
    public void Con_otro_largo_dice_cuantos_caracteres_lleva(string? texto)
    {
        Assert.Equal(["El RFC debe tener 12 caracteres (persona moral) o 13 (persona física)."], Errores(texto));
    }

    [Theory]
    [InlineData("AB1010101AB1")] // un número entre las letras
    [InlineData("ABC011301AB1")] // mes 13
    [InlineData("ABC010230AB1")] // 30 de febrero
    [InlineData("ABC010229AB1")] // 2001 no es bisiesto
    [InlineData("ABC010101AB-")]
    [InlineData("ABC010101ABB")] // el último es un número o A
    [InlineData("ABC010101Ñ11")]
    [InlineData("ABC 10101AB1")]
    [InlineData("ABCD10101AB12")]
    public void Con_otra_forma_o_una_fecha_que_no_existe_explica_el_formato(string texto)
    {
        Assert.Equal(
            ["El RFC no tiene un formato válido: son 3 o 4 letras, una fecha (AAMMDD) y 3 caracteres de homoclave, por "
                + "ejemplo ABC010101AB1."],
            Errores(texto));
    }

    [Fact]
    public void El_error_va_en_el_campo_indicado()
    {
        Assert.Equal([Rfc.MensajeDeLongitud], Errores("X", "rfcDelCliente"));
        Assert.Equal([Rfc.MensajeDeFormato], Errores("AB1010101AB1", "rfcDelCliente"));
    }

    [Fact]
    public void Lo_que_viene_de_la_base_no_se_vuelve_a_validar()
    {
        Assert.Equal("TSTABCDEF123", Rfc.Reconstituir("TSTABCDEF123").Valor);
    }
}
