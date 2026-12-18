using Zurqen.Compartido.Dominio;

namespace Zurqen.Nucleo.Dominio.Empresas;

/// <summary>
/// El logotipo de la empresa (RF-NUC-10): PNG o JPEG de hasta 1 MB. El tipo sale del contenido, nunca del nombre ni de
/// lo que diga quien lo sube; no se acepta SVG, que puede llevar código (S2, D6). La imagen vive en
/// <c>IAlmacenArchivos</c>; aquí solo está dónde. Cada logotipo tiene un archivo nuevo.
/// </summary>
public sealed record Logotipo
{
    public const int BytesMaximos = 1024 * 1024;

    public const string Campo = "archivo";

    public const string MensajeDeVacio = "Elige la imagen del logotipo.";

    public const string MensajeDeTamano = "El logotipo no puede pesar más de 1 MB.";

    public const string MensajeDeFormato = "El logotipo debe ser una imagen PNG o JPEG.";

    private Logotipo(string archivo, string tipoDeContenido, int bytes)
    {
        Archivo = archivo;
        TipoDeContenido = tipoDeContenido;
        Bytes = bytes;
    }

    /// <summary>Su clave en el almacén de archivos de la empresa.</summary>
    public string Archivo { get; }

    /// <summary><c>image/png</c> o <c>image/jpeg</c>.</summary>
    public string TipoDeContenido { get; }

    public int Bytes { get; }

    /// <summary>Cambia con cada logotipo: sirve para que el navegador no muestre el anterior.</summary>
    public string Version => Path.GetFileNameWithoutExtension(Archivo);

    public static Resultado<Logotipo> Crear(ReadOnlySpan<byte> contenido)
    {
        if (contenido.IsEmpty)
        {
            return ErrorDeValidacion.EnCampo(Campo, MensajeDeVacio);
        }

        if (contenido.Length > BytesMaximos)
        {
            return ErrorDeValidacion.EnCampo(Campo, MensajeDeTamano);
        }

        if (EsPng(contenido))
        {
            return new Logotipo(ArchivoNuevo("png"), "image/png", contenido.Length);
        }

        return EsJpeg(contenido)
            ? new Logotipo(ArchivoNuevo("jpg"), "image/jpeg", contenido.Length)
            : ErrorDeValidacion.EnCampo(Campo, MensajeDeFormato);
    }

    private static string ArchivoNuevo(string extension) => $"logotipo/{Guid.CreateVersion7():N}.{extension}";

    /// <summary>La firma de PNG y su primer bloque, que siempre es IHDR.</summary>
    private static bool EsPng(ReadOnlySpan<byte> contenido) =>
        contenido.StartsWith<byte>([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A])
        && contenido.Length > 16
        && contenido[12..16].SequenceEqual("IHDR"u8);

    /// <summary>Inicio de imagen y el primer marcador.</summary>
    private static bool EsJpeg(ReadOnlySpan<byte> contenido) => contenido.StartsWith<byte>([0xFF, 0xD8, 0xFF]);
}
