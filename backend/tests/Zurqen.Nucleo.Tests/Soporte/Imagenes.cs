namespace Zurqen.Nucleo.Tests.Soporte;

/// <summary>Contenidos para las pruebas del logotipo (RF-NUC-10).</summary>
internal static class Imagenes
{
    /// <summary>Un PNG real de 1 × 1.</summary>
    public static byte[] Png => Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==");

    /// <summary>El inicio de un JPEG (JFIF).</summary>
    public static byte[] Jpeg => [0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, (byte)'J', (byte)'F', (byte)'I', (byte)'F', 0x00];

    public static byte[] Svg => "<svg xmlns=\"http://www.w3.org/2000/svg\"><script>alert(1)</script></svg>"u8.ToArray();

    /// <summary>Un PNG con relleno hasta ese tamaño.</summary>
    public static byte[] PngDe(int bytes)
    {
        var contenido = new byte[bytes];
        Png.CopyTo(contenido, 0);
        return contenido;
    }
}
