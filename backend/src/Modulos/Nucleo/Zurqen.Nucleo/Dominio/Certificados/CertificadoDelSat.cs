using System.Globalization;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using Zurqen.Compartido.Dominio;

namespace Zurqen.Nucleo.Dominio.Certificados;

/// <summary>
/// Lo que dice un archivo <c>.cer</c> del SAT (X.509): para qué es, su número, de quién y hasta cuándo sirve. El emisor se
/// reconoce por su nombre, no por la firma de la autoridad certificadora: un certificado falso no pasa del PAC ni del SAT.
/// </summary>
public sealed class CertificadoDelSat
{
    public const string Campo = "certificado";

    /// <summary>Los del SAT pesan alrededor de 2 KB.</summary>
    public const int BytesMaximos = 16 * 1024;

    public const int LongitudDelNumero = 20;

    public const string MensajeDeVacio = "Elige el archivo .cer.";

    public const string MensajeDeArchivo = "El archivo no es un certificado; elige el .cer que descargaste del SAT.";

    public const string MensajeDeEmisor = "El certificado no es un CSD ni una e.firma emitidos por el SAT.";

    private const string NombreDelSat = "SERVICIO DE ADMINISTRACION TRIBUTARIA";

    /// <summary>organizationName.</summary>
    private const string OidDeOrganizacion = "2.5.4.10";

    /// <summary>
    /// x500UniqueIdentifier: el RFC del titular y, si es persona moral, también el de su representante
    /// ("ABC010101AB1 / LOAA800101AB1").
    /// </summary>
    private const string OidDelRfc = "2.5.4.45";

    private const X509KeyUsageFlags Firma = X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.NonRepudiation;

    /// <summary>Solo la e.firma cifra datos y acuerda llaves; el CSD únicamente firma.</summary>
    private const X509KeyUsageFlags SoloDeLaEFirma =
        X509KeyUsageFlags.DataEncipherment | X509KeyUsageFlags.KeyAgreement;

    private CertificadoDelSat(
        TipoDeCertificado tipo,
        string numero,
        Rfc rfc,
        DateTimeOffset vigenteDesde,
        DateTimeOffset vigenteHasta,
        byte[] contenido)
    {
        Tipo = tipo;
        Numero = numero;
        Rfc = rfc;
        VigenteDesde = vigenteDesde;
        VigenteHasta = vigenteHasta;
        Contenido = contenido;
    }

    public TipoDeCertificado Tipo { get; }

    /// <summary>El número de certificado de 20 dígitos, como va en el CFDI.</summary>
    public string Numero { get; }

    public Rfc Rfc { get; }

    public DateTimeOffset VigenteDesde { get; }

    public DateTimeOffset VigenteHasta { get; }

    /// <summary>El certificado en DER. Es público: viaja en cada CFDI.</summary>
    public byte[] Contenido { get; }

    public static Resultado<CertificadoDelSat> Leer(ReadOnlySpan<byte> archivo)
    {
        if (archivo.IsEmpty)
        {
            return ErrorDeValidacion.EnCampo(Campo, MensajeDeVacio);
        }

        if (archivo.Length > BytesMaximos)
        {
            return ErrorDeValidacion.EnCampo(Campo, MensajeDeArchivo);
        }

        try
        {
            using var x509 = X509CertificateLoader.LoadCertificate(archivo);
            using var llavePublica = x509.GetRSAPublicKey();
            return llavePublica is not null
                && EsDelSat(x509)
                && Usos(x509) is { } usos && usos.HasFlag(Firma)
                && LeerNumero(x509) is { } numero
                && LeerRfc(x509) is { } rfc
                ? new CertificadoDelSat(
                    (usos & SoloDeLaEFirma) == 0 ? TipoDeCertificado.Csd : TipoDeCertificado.EFirma,
                    numero,
                    rfc,
                    x509.NotBefore.ToUniversalTime(),
                    x509.NotAfter.ToUniversalTime(),
                    x509.RawData)
                : ErrorDeValidacion.EnCampo(Campo, MensajeDeEmisor);
        }
        catch (CryptographicException)
        {
            return ErrorDeValidacion.EnCampo(Campo, MensajeDeArchivo);
        }
    }

    /// <summary>
    /// Por qué no sirve como <paramref name="tipo"/> de la empresa en este momento (RF-NUC-07, RF-NUC-08), o null.
    /// </summary>
    public Error? RevisarPara(TipoDeCertificado tipo, Rfc empresa, DateTimeOffset ahora)
    {
        if (Tipo != tipo)
        {
            return new ErrorDeRegla(tipo == TipoDeCertificado.Csd
                ? "Estos archivos son de una e.firma; para facturar sube el CSD."
                : "Estos archivos son de un CSD; para los servicios del SAT sube la e.firma.");
        }

        if (Rfc != empresa)
        {
            return new ErrorDeRegla(
                $"El certificado es del RFC {Rfc} y la empresa tiene el RFC {empresa}.");
        }

        if (ahora > VigenteHasta)
        {
            return new ErrorDeRegla("El certificado ya venció; sube uno vigente.");
        }

        return ahora < VigenteDesde
            ? new ErrorDeRegla("El certificado todavía no está vigente.")
            : null;
    }

    /// <summary>
    /// Abre la llave privada con su contraseña y comprueba que es la de este certificado, firmando y verificando un texto
    /// de prueba. Regresa por qué no sirve, o null.
    /// </summary>
    public Error? RevisarLlave(LlavePrivadaCifrada llave, string contrasena)
    {
        using var privada = llave.Abrir(contrasena);
        if (privada is null)
        {
            return new ErrorDeRegla("La contraseña no abre la llave privada; revisa que sea la de estos archivos.");
        }

        var prueba = "ZURQEN"u8;
        var firma = privada.SignData(prueba, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using var x509 = X509CertificateLoader.LoadCertificate(Contenido);
        using var publica = x509.GetRSAPublicKey()!;
        return publica.VerifyData(prueba, firma, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1)
            ? null
            : new ErrorDeRegla("La llave privada no corresponde al certificado; elige el .cer y el .key del mismo trámite.");
    }

    private static bool EsDelSat(X509Certificate2 x509) =>
        Valor(x509.IssuerName, OidDeOrganizacion) is { } emisor && SinAcentos(emisor) == NombreDelSat;

    private static X509KeyUsageFlags? Usos(X509Certificate2 x509) =>
        x509.Extensions.OfType<X509KeyUsageExtension>().SingleOrDefault()?.KeyUsages;

    /// <summary>El SAT escribe los 20 dígitos del número como texto dentro del número de serie.</summary>
    private static string? LeerNumero(X509Certificate2 x509)
    {
        var numero = Encoding.Latin1.GetString(x509.SerialNumberBytes.Span);
        return numero.Length == LongitudDelNumero && numero.All(char.IsAsciiDigit) ? numero : null;
    }

    private static Rfc? LeerRfc(X509Certificate2 x509)
    {
        var titular = Valor(x509.SubjectName, OidDelRfc)?.Split('/')[0];
        var rfc = Rfc.Crear(titular);
        return rfc.EsExito ? rfc.Valor : null;
    }

    private static string? Valor(X500DistinguishedName nombre, string oid) => nombre
        .EnumerateRelativeDistinguishedNames()
        .FirstOrDefault(parte => !parte.HasMultipleElements && parte.GetSingleElementType().Value == oid)
        ?.GetSingleElementValue();

    private static string SinAcentos(string texto) => string.Concat(texto
        .Normalize(NormalizationForm.FormD)
        .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark))
        .ToUpperInvariant();
}
