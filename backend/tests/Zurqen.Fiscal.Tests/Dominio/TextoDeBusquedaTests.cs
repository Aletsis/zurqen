using Zurqen.Fiscal.Dominio.Catalogos;

namespace Zurqen.Fiscal.Tests.Dominio;

public sealed class TextoDeBusquedaTests
{
    [Theory]
    [InlineData("Crédito  Ñandú", "credito nandu")]
    [InlineData("  Fecha_Inicio_Vigencia ", "fecha inicio vigencia")]
    [InlineData("c_RegimenFiscal", "c regimenfiscal")]
    [InlineData("ÁÉÍÓÚÜ", "aeiouu")]
    [InlineData("   ", "")]
    [InlineData(null, "")]
    public void Normaliza_sin_acentos_en_minusculas_y_con_un_espacio(string? texto, string esperado) =>
        Assert.Equal(esperado, TextoDeBusqueda.Normalizar(texto));

    [Fact]
    public void Separa_las_palabras_sin_repetirlas()
    {
        Assert.Equal(["servicio", "credito"], TextoDeBusqueda.Palabras(" Servicio  crédito servicio "));
        Assert.Empty(TextoDeBusqueda.Palabras(null));
        Assert.Empty(TextoDeBusqueda.Palabras("  "));
    }
}
