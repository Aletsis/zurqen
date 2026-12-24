using System.Formats.Asn1;
using System.Security.Cryptography;
using Zurqen.Compartido.Dominio;

namespace Zurqen.Nucleo.Dominio.Certificados;

/// <summary>El archivo <c>.key</c> del SAT: una llave privada PKCS#8 cifrada con la contraseña de quien la generó.</summary>
public sealed class LlavePrivadaCifrada
{
    public const string Campo = "llave";

    public const int BytesMaximos = 16 * 1024;

    public const string MensajeDeVacio = "Elige el archivo .key.";

    public const string MensajeDeArchivo = "El archivo no es una llave privada del SAT; elige el .key.";

    private readonly ReadOnlyMemory<byte> contenido;

    private LlavePrivadaCifrada(ReadOnlyMemory<byte> contenido) => this.contenido = contenido;

    public ReadOnlySpan<byte> Contenido => contenido.Span;

    /// <summary>
    /// Solo revisa la forma del archivo, para distinguir un archivo equivocado de una contraseña incorrecta.
    /// </summary>
    public static Resultado<LlavePrivadaCifrada> Leer(ReadOnlyMemory<byte> archivo)
    {
        if (archivo.IsEmpty)
        {
            return ErrorDeValidacion.EnCampo(Campo, MensajeDeVacio);
        }

        return archivo.Length <= BytesMaximos && TieneForma(archivo)
            ? new LlavePrivadaCifrada(archivo)
            : ErrorDeValidacion.EnCampo(Campo, MensajeDeArchivo);
    }

    /// <summary>La llave abierta, que hay que liberar, o null si la contraseña no es la suya.</summary>
    public RSA? Abrir(ReadOnlySpan<char> contrasena)
    {
        var rsa = RSA.Create();
        try
        {
            rsa.ImportEncryptedPkcs8PrivateKey(contrasena, contenido.Span, out _);
            return rsa;
        }
        catch (CryptographicException)
        {
            rsa.Dispose();
            return null;
        }
    }

    /// <summary>EncryptedPrivateKeyInfo (RFC 5958): el algoritmo, que empieza con su OID, y los datos cifrados.</summary>
    private static bool TieneForma(ReadOnlyMemory<byte> archivo)
    {
        try
        {
            var llave = new AsnReader(archivo, AsnEncodingRules.BER).ReadSequence();
            llave.ReadSequence().ReadObjectIdentifier();
            llave.ReadOctetString();
            return true;
        }
        catch (AsnContentException)
        {
            return false;
        }
    }
}
