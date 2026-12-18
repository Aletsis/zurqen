using Zurqen.Compartido.Dominio;

namespace Zurqen.Compartido.Tests.Dominio;

/// <summary>RF-NUC-01 y RF-COM-01: el correo de una persona o de un cliente.</summary>
public sealed class CorreoElectronicoTests
{
    [Theory]
    [InlineData("  Ana@Empresa.MX ", "ana@empresa.mx")]
    [InlineData("a@b.co", "a@b.co")]
    public void El_correo_se_guarda_sin_espacios_y_en_minusculas(string texto, string esperado)
    {
        Assert.Equal(esperado, CorreoElectronico.Crear(texto).Valor.Valor);
        Assert.Equal(esperado, CorreoElectronico.Crear(texto).Valor.ToString());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("ana")]
    [InlineData("ana@empresa")]
    [InlineData("@empresa.mx")]
    [InlineData("ana@@empresa.mx")]
    [InlineData("ana lopez@empresa.mx")]
    public void Un_correo_sin_forma_de_correo_se_rechaza(string? texto)
    {
        var error = Assert.IsType<ErrorDeValidacion>(CorreoElectronico.Crear(texto).Error);

        Assert.Equal(["Escribe un correo válido, por ejemplo ana@empresa.mx."], error.Errores["correo"]);
    }

    [Fact]
    public void El_correo_admite_hasta_254_caracteres()
    {
        var dominio = "@empresa.mx";
        var justo = new string('a', CorreoElectronico.LongitudMaxima - dominio.Length) + dominio;

        Assert.True(CorreoElectronico.Crear(justo).EsExito);
        Assert.False(CorreoElectronico.Crear("a" + justo).EsExito);
        Assert.Equal(254, CorreoElectronico.LongitudMaxima);
    }

    [Fact]
    public void Normalizar_sin_texto_es_vacio()
    {
        Assert.Equal(string.Empty, CorreoElectronico.Normalizar(null));
    }

    [Fact]
    public void El_error_va_en_el_campo_que_se_pide()
    {
        var error = Assert.IsType<ErrorDeValidacion>(CorreoElectronico.Crear("ana", "correoDeCobranza").Error);

        Assert.Equal(["correoDeCobranza"], error.Errores.Keys);
    }

    [Fact]
    public void Reconstituir_conserva_el_valor() =>
        Assert.Equal("ana@empresa.mx", CorreoElectronico.Reconstituir("ana@empresa.mx").Valor);
}
