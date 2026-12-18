using System.Formats.Asn1;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;

namespace Zurqen.Nucleo.Tests.Soporte;

/// <summary>Un .cer y su .key, con la contraseña.</summary>
public sealed record ArchivosDePrueba(byte[] Certificado, byte[] Llave, string Contrasena);

/// <summary>
/// CSD y e.firma con la misma forma que los del SAT (emisor, número de serie, RFC del titular y usos de la llave), pero
/// hechos aquí: no están firmados por el SAT.
/// </summary>
public static class CertificadosDePrueba
{
    public const string Contrasena = "12345678a";

    public const string Numero = "30001000000500003416";

    public const X509KeyUsageFlags UsosDeCsd = X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.NonRepudiation;

    public const X509KeyUsageFlags UsosDeEFirma =
        UsosDeCsd | X509KeyUsageFlags.DataEncipherment | X509KeyUsageFlags.KeyAgreement;

    /// <summary>
    /// Una llave (de 1024 bits, desechable) cifrada con openssl en el formato exacto de las del SAT: PBES2 con 3DES y
    /// HMAC-SHA1, que .NET sabe leer pero no escribir.
    /// </summary>
    public const string LlaveComoLasDelSat =
        "MIICzjBIBgkqhkiG9w0BBQ0wOzAjBgkqhkiG9w0BBQwwFgQQpVX9UIG1iBif8nwL/Y4QBQICCAAwFAYIKoZIhvcNAwcECLthUF4K"
        + "fA53BIICgE5FJ/AXeLXR5hrVjwPYvopPuUoG3I/aHKxGMMh6cUGEo+b8LxMG+lm3Bt1tEW33+T0yetabzPZjkhFi2Gtz7UMBv6yd"
        + "KDvV7xuSP76YTB0n9UU4QtbEcts6FDzM+wwYwqvuIRfso43UXRzQOSV4n6Z6Bl5N7KDjtsfWlXB18QHcZiowmekywjLpvnpqb/q0"
        + "duweR7NQ7BkAZHbJEZ85PYbKBqrUgJ81bCaQw/DV8iDKRSyCTAGhsuyNQEMw8tzbVr3yjYlq4SV3Zbjmhs0o05vFrTUH3RTBMUS6"
        + "4kb/XuVkl/5Kg8ABXneSA5Q86jVd5xnzsWsUf/F+mTxCOOjYs0O0oJNT0QTfgq9QlpkBzTdIhxR1180Kq2hhFun/9mwT38R1+oKa"
        + "LOwJo75nlVPVtz11RNdtQA8jr2aeUpF/SRNgcfB2HwAXkv0WpG85p64GuIx4/0M/XYPFjFBi8N3sBrHU4J6qGeJRjIKhJ9xLwuPm"
        + "GE9foJTIz79mJ4bq2f6sp3ghn/xj5Q4X2NmZKFGeUVgunFiM/Dv4rx+pfCHQ9wwM9fqC4o9gV8M0VHY8B+zSaA+uJee/a8rrHB6h"
        + "mYIWSSqeq0nWzkL+RqN3btLdP1NQnxf43QX42nUfA0NV6Fuv6Ch12It50X85ks1DTBtARsJw5PWZBF56UYVHXqsqMx8QS+ov6Ylt"
        + "jTNN+5Xrj5shFmGdV1LbDIUT2L22GiHYoOOdG03e+7UawPMKP7hRuPEmsYF5r8BEdF7wHzHhUBsEopqAUuVW0I0KQUMJD65zI0hI"
        + "aIKigHfbd1pwPhKSCeGshONNzbd2zL2POx+1IT6gRjz6ArbkT+myv3oIn+8BhLM=";

    // Generar una llave RSA es lento: las pruebas comparten estas dos.
    private static readonly RSA Llave = RSA.Create(2048);
    private static readonly RSA OtraLlave = RSA.Create(2048);

    public static ArchivosDePrueba Csd(
        string rfc, string numero = Numero, DateTimeOffset? desde = null, DateTimeOffset? hasta = null) =>
        new(Cer(rfc, UsosDeCsd, numero, desde, hasta), Key(), Contrasena);

    public static ArchivosDePrueba EFirma(string rfc, string numero = "30001000000500003417") =>
        new(Cer(rfc, UsosDeEFirma, numero), Key(), Contrasena);

    /// <param name="titular">El x500UniqueIdentifier completo; null para no ponerlo.</param>
    /// <param name="usos">Null para no poner la extensión.</param>
    /// <param name="emisor">organizationName de quien lo emite; null para no ponerlo.</param>
    public static byte[] Cer(
        string? titular,
        X509KeyUsageFlags? usos = UsosDeCsd,
        string numero = Numero,
        DateTimeOffset? desde = null,
        DateTimeOffset? hasta = null,
        string? emisor = "SERVICIO DE ADMINISTRACION TRIBUTARIA")
    {
        var solicitud = new CertificateRequest(
            Nombre(("2.5.4.3", "EMPRESA DE PRUEBA"), ("2.5.4.45", titular), ("2.5.4.5", " / LOAA800101HNLPNN01")),
            Llave,
            HashAlgorithmName.SHA256,
            RSASignaturePadding.Pkcs1);
        if (usos is { } u)
        {
            solicitud.CertificateExtensions.Add(new X509KeyUsageExtension(u, critical: true));
        }

        using var certificado = solicitud.Create(
            Nombre(("2.5.4.3", "AC UAT"), ("2.5.4.10", emisor)),
            X509SignatureGenerator.CreateForRSA(OtraLlave, RSASignaturePadding.Pkcs1),
            desde ?? DateTimeOffset.UtcNow.AddYears(-1),
            hasta ?? DateTimeOffset.UtcNow.AddYears(3),
            Encoding.ASCII.GetBytes(numero));
        return certificado.RawData;
    }

    public static byte[] Key(string contrasena = Contrasena) => Cifrar(Llave, contrasena);

    public static byte[] KeyDeOtroCertificado() => Cifrar(OtraLlave, Contrasena);

    /// <summary>Un certificado que no es RSA, como los que no emite el SAT.</summary>
    public static byte[] CerDeCurvaEliptica()
    {
        using var curva = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var solicitud = new CertificateRequest(
            Nombre(("2.5.4.10", "SERVICIO DE ADMINISTRACION TRIBUTARIA"), ("2.5.4.45", "ABC010101AB1")),
            curva,
            HashAlgorithmName.SHA256);
        solicitud.CertificateExtensions.Add(new X509KeyUsageExtension(UsosDeCsd, critical: true));
        using var certificado = solicitud.Create(
            solicitud.SubjectName,
            X509SignatureGenerator.CreateForECDsa(curva),
            DateTimeOffset.UtcNow.AddYears(-1),
            DateTimeOffset.UtcNow.AddYears(1),
            Encoding.ASCII.GetBytes(Numero));
        return certificado.RawData;
    }

    private static byte[] Cifrar(RSA llave, string contrasena) => llave.ExportEncryptedPkcs8PrivateKey(
        contrasena, new PbeParameters(PbeEncryptionAlgorithm.Aes256Cbc, HashAlgorithmName.SHA256, 2048));

    private static X500DistinguishedName Nombre(params (string Oid, string? Valor)[] partes)
    {
        var nombre = new X500DistinguishedNameBuilder();
        foreach (var (oid, valor) in partes)
        {
            if (valor is not null)
            {
                nombre.Add(oid, valor, UniversalTagNumber.UTF8String);
            }
        }

        return nombre.Build();
    }
}
