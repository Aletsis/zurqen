using System.Security.Cryptography;
using System.Text;
using Zurqen.Compartido.Aplicacion.Cifrado;
using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Contratos.Certificados;
using Zurqen.Nucleo.Dominio.Certificados;

namespace Zurqen.Nucleo.Aplicacion.Certificados;

/// <summary>
/// RF-FAC-02 y RNF-SEG-03: abre la llave del CSD solo mientras firma, y borra de la memoria lo que descifró.
/// </summary>
public sealed class SelladorConCsd(CsdParaSellar csd, ICifradorDeSecretos cifrador) : ISelladorConCsd
{
    public async Task<Resultado<SelloDeCsd>> SellarAsync(Func<string, string> cadenaOriginal, CancellationToken ct)
    {
        var activo = await csd.ObtenerAsync(ct);
        if (activo.Error is { } error)
        {
            return error;
        }

        var certificado = activo.Valor;
        var cadena = Encoding.UTF8.GetBytes(cadenaOriginal(certificado.Numero));
        using var llave = Abrir(certificado);
        return new SelloDeCsd(
            certificado.Numero,
            Convert.ToBase64String(certificado.Contenido),
            Convert.ToBase64String(llave.SignData(cadena, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1)));
    }

    private RSA Abrir(Certificado certificado)
    {
        var llave = cifrador.Descifrar(
            certificado.LlavePrivada, Certificado.ContextoDeLaLlave(certificado.EmpresaId, certificado.Numero));
        var bytes = cifrador.Descifrar(
            certificado.Contrasena, Certificado.ContextoDeLaContrasena(certificado.EmpresaId, certificado.Numero));
        var contrasena = Encoding.UTF8.GetChars(bytes);
        try
        {
            // Se comprobó al subirlo: si ahora no abre, los datos guardados están dañados.
            return LlavePrivadaCifrada.Leer(llave).Valor.Abrir(contrasena)
                ?? throw new CryptographicException("La contraseña guardada no abre la llave del CSD.");
        }
        finally
        {
            CryptographicOperations.ZeroMemory(llave);
            CryptographicOperations.ZeroMemory(bytes);
            Array.Clear(contrasena);
        }
    }
}
