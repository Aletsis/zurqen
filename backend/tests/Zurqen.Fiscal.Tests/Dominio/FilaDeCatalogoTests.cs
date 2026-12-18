using Zurqen.Fiscal.Dominio.Catalogos;

namespace Zurqen.Fiscal.Tests.Dominio;

/// <summary>Cómo se leen las celdas del catCFDI: claves con ceros, fechas vacías y números que Excel guarda como double.</summary>
public sealed class FilaDeCatalogoTests
{
    private static FilaDeCatalogo Fila(params object?[] celdas) =>
        new("c_Prueba", 7, celdas, new Dictionary<string, int> { ["clave"] = 0, ["fecha inicio de vigencia"] = 1 });

    [Theory]
    [InlineData(1.0d, 2, "01")]
    [InlineData(601.0d, 3, "601")]
    [InlineData("1234", 3, "1234")]
    [InlineData("A1", 3, "A1")]
    [InlineData("1A", 3, "1A")]
    public void Completa_con_ceros_solo_las_claves_numericas_mas_cortas_que_su_ancho(object celda, int ancho, string clave)
    {
        Assert.Equal(clave, Fila(celda).Clave("clave", ancho));
    }

    [Fact]
    public void Sin_ancho_la_clave_queda_como_viene()
    {
        Assert.Equal("1", Fila(1.0d).Clave("clave"));
    }

    [Fact]
    public void Una_fecha_de_una_columna_que_no_existe_es_null()
    {
        var fila = Fila("01", new DateTime(2022, 1, 1));

        Assert.Equal(new DateOnly(2022, 1, 1), fila.FechaDe("inicio", "vigencia"));
        Assert.Null(fila.FechaDe("fin", "vigencia"));
    }

    [Theory]
    [InlineData("0")]
    [InlineData(" 0 ")]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(0.0d)]
    public void El_SAT_marca_sin_fecha_con_cero_o_con_la_celda_vacia(object celda)
    {
        Assert.Null(FilaDeCatalogo.Fecha(celda, "hoja c_Prueba, fila 7"));
    }

    [Theory]
    [InlineData(601.0d, "601")]
    [InlineData(1.5d, "1.5")]
    [InlineData(-6.0d, "-6")]
    [InlineData(0.16d, "0.16")]
    public void Un_numero_se_lee_como_texto_sin_decimales_de_sobra(double celda, string texto)
    {
        Assert.Equal(texto, FilaDeCatalogo.ComoTexto(celda));
    }
}
