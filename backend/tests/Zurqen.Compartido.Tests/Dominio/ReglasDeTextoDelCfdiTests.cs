using Zurqen.Compartido.Dominio.CatalogosSat;

namespace Zurqen.Compartido.Tests.Dominio;

public sealed class ReglasDeTextoDelCfdiTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Peñón & Cía. \"Norte\"\r\n\tSucursal")]
    public void Lo_demas_se_admite(string? texto) => Assert.Null(ReglasDeTextoDelCfdi.Revisar("nombre", texto));

    [Fact]
    public void La_barra_separa_los_datos_de_la_cadena_original_y_no_se_admite() =>
        Assert.Equal(
            ["El SAT no admite el carácter | en las facturas. Quítalo."],
            ReglasDeTextoDelCfdi.Revisar("nombre", "Aceros | Norte")!.Errores["nombre"]);

    [Theory]
    [InlineData("Aceros\u000bNorte")]
    [InlineData("\u001fAceros")]
    public void Los_caracteres_de_control_no_caben_en_un_XML(string texto) =>
        Assert.Equal(
            ["El texto trae un carácter invisible que las facturas no admiten. Bórralo y escríbelo otra vez."],
            ReglasDeTextoDelCfdi.Revisar("nombre", texto)!.Errores["nombre"]);
}
