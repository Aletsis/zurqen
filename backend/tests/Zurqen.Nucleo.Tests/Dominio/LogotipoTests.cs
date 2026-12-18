using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Dominio.Empresas;
using Zurqen.Nucleo.Tests.Soporte;

namespace Zurqen.Nucleo.Tests.Dominio;

/// <summary>RF-NUC-10 (S2, D6): PNG o JPEG de hasta 1 MB, reconocidos por su contenido.</summary>
public sealed class LogotipoTests
{
    private static string[] Errores(byte[] contenido)
    {
        var errores = Assert.IsType<ErrorDeValidacion>(Logotipo.Crear(contenido).Error).Errores;
        return Assert.Single(errores, e => e.Key == "archivo").Value;
    }

    [Fact]
    public void Reconoce_PNG_y_JPEG_por_su_contenido()
    {
        var png = Logotipo.Crear(Imagenes.Png).Valor;
        var jpeg = Logotipo.Crear(Imagenes.Jpeg).Valor;

        Assert.Equal(("image/png", Imagenes.Png.Length), (png.TipoDeContenido, png.Bytes));
        Assert.Matches("^logotipo/[0-9a-f]{32}\\.png$", png.Archivo);
        Assert.Equal(("image/jpeg", Imagenes.Jpeg.Length), (jpeg.TipoDeContenido, jpeg.Bytes));
        Assert.Matches("^logotipo/[0-9a-f]{32}\\.jpg$", jpeg.Archivo);
    }

    [Fact]
    public void Cada_logotipo_tiene_su_archivo_y_su_version()
    {
        var uno = Logotipo.Crear(Imagenes.Png).Valor;
        var otro = Logotipo.Crear(Imagenes.Png).Valor;

        Assert.NotEqual(uno.Version, otro.Version);
        Assert.Equal($"logotipo/{uno.Version}.png", uno.Archivo);
    }

    [Fact]
    public void Admite_hasta_1_MB()
    {
        Assert.True(Logotipo.Crear(Imagenes.PngDe(1_048_576)).EsExito);
        Assert.Equal(["El logotipo no puede pesar más de 1 MB."], Errores(Imagenes.PngDe(1_048_577)));
    }

    [Fact]
    public void Sin_contenido_pide_la_imagen()
    {
        Assert.Equal(["Elige la imagen del logotipo."], Errores([]));
    }

    public static TheoryData<byte[]> NoSonImagenes =>
        new(Imagenes.Svg, Imagenes.Png[..8], Imagenes.Png[..16], [.. Imagenes.Png[..12], .. "IDAT12345"u8], [0xFF, 0xD8], [.. "GIF89a"u8],
            [.. "NO ES PNG   IHDR12345"u8]);

    [Theory]
    [MemberData(nameof(NoSonImagenes))]
    public void Otro_contenido_se_rechaza(byte[] contenido)
    {
        Assert.Equal(["El logotipo debe ser una imagen PNG o JPEG."], Errores(contenido));
    }
}
