using System.Security.Cryptography;
using System.Text;
using Zurqen.Compartido.Aplicacion.Cifrado;
using Zurqen.Compartido.Dominio;

namespace Zurqen.Compartido.Infraestructura.Cifrado;

/// <summary>
/// Cifrado de sobre con AES-256-GCM (S2, D5): cada secreto tiene su llave de datos aleatoria y la llave maestra solo cifra
/// llaves de datos. El sobre es: formato (1 byte), llave de datos cifrada y contenido cifrado; cada parte cifrada lleva
/// su nonce, los datos y su etiqueta.
/// </summary>
public sealed class CifradorDeSobre(IProveedorLlaves llaves) : ICifradorDeSecretos
{
    private const byte Formato = 1;
    private const int BytesDeLlave = 32;
    private const int BytesDeNonce = 12;
    private const int BytesDeEtiqueta = 16;
    private const int BytesAgregados = BytesDeNonce + BytesDeEtiqueta;
    private const int InicioDelContenido = 1 + BytesDeLlave + BytesAgregados;

    public SecretoCifrado Cifrar(ReadOnlySpan<byte> claro, string contexto)
    {
        var version = llaves.VersionActual;
        var asociados = Asociados(version, contexto);
        var sobre = new byte[InicioDelContenido + claro.Length + BytesAgregados];
        sobre[0] = Formato;

        Span<byte> llaveDeDatos = stackalloc byte[BytesDeLlave];
        RandomNumberGenerator.Fill(llaveDeDatos);
        try
        {
            Cerrar(llaves.Obtener(version).Span, llaveDeDatos, asociados, sobre.AsSpan(1..InicioDelContenido));
            Cerrar(llaveDeDatos, claro, asociados, sobre.AsSpan(InicioDelContenido));
        }
        finally
        {
            CryptographicOperations.ZeroMemory(llaveDeDatos);
        }

        return new SecretoCifrado(version, sobre);
    }

    public byte[] Descifrar(SecretoCifrado secreto, string contexto)
    {
        ReadOnlySpan<byte> sobre = secreto.Sobre;
        if (sobre.Length < InicioDelContenido + BytesAgregados || sobre[0] != Formato)
        {
            throw new CryptographicException("El secreto no tiene un formato conocido.");
        }

        var asociados = Asociados(secreto.VersionDeLlave, contexto);
        var claro = new byte[sobre.Length - InicioDelContenido - BytesAgregados];
        Span<byte> llaveDeDatos = stackalloc byte[BytesDeLlave];
        try
        {
            Abrir(llaves.Obtener(secreto.VersionDeLlave).Span, sobre[1..InicioDelContenido], asociados, llaveDeDatos);
            Abrir(llaveDeDatos, sobre[InicioDelContenido..], asociados, claro);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(llaveDeDatos);
        }

        return claro;
    }

    private static byte[] Asociados(int version, string contexto) => Encoding.UTF8.GetBytes($"{version}|{contexto}");

    private static void Cerrar(
        ReadOnlySpan<byte> llave, ReadOnlySpan<byte> claro, ReadOnlySpan<byte> asociados, Span<byte> destino)
    {
        var nonce = destino[..BytesDeNonce];
        RandomNumberGenerator.Fill(nonce);
        using var aes = new AesGcm(llave, BytesDeEtiqueta);
        aes.Encrypt(nonce, claro, destino[BytesDeNonce..^BytesDeEtiqueta], destino[^BytesDeEtiqueta..], asociados);
    }

    private static void Abrir(
        ReadOnlySpan<byte> llave, ReadOnlySpan<byte> cifrado, ReadOnlySpan<byte> asociados, Span<byte> claro)
    {
        using var aes = new AesGcm(llave, BytesDeEtiqueta);
        aes.Decrypt(
            cifrado[..BytesDeNonce],
            cifrado[BytesDeNonce..^BytesDeEtiqueta],
            cifrado[^BytesDeEtiqueta..],
            claro,
            asociados);
    }
}
