using System.Security.Cryptography;
using System.Text;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Aplicacion.Cifrado;
using Zurqen.Compartido.Dominio;
using Zurqen.Facturacion.Dominio.Pac;

namespace Zurqen.Facturacion.Aplicacion.Pac;

/// <summary>Cifra y abre el token o la contraseña de una cuenta con la llave maestra, como el CSD (RNF-SEG-03).</summary>
public sealed class CredencialesDelPac(ICifradorDeSecretos cifrador, IEmpresaActual empresaActual)
{
    public SecretoCifrado Cifrar(CuentaDePac cuenta, string secreto)
    {
        var bytes = Encoding.UTF8.GetBytes(secreto);
        try
        {
            return cifrador.Cifrar(bytes, Contexto(cuenta));
        }
        finally
        {
            CryptographicOperations.ZeroMemory(bytes);
        }
    }

    /// <summary>null si la cuenta no tiene credenciales o no se pueden abrir, por ejemplo porque se perdió la llave maestra.</summary>
    public AccesoAlPac? Abrir(CuentaDePac cuenta)
    {
        if (cuenta.Secreto is not { } cifrado)
        {
            return null;
        }

        try
        {
            var bytes = cifrador.Descifrar(cifrado, Contexto(cuenta));
            var secreto = Encoding.UTF8.GetString(bytes);
            CryptographicOperations.ZeroMemory(bytes);
            return new AccesoAlPac(cuenta.Ambiente, cuenta.Acceso, cuenta.Usuario, secreto);
        }
        catch (CryptographicException)
        {
            return null;
        }
    }

    private string Contexto(CuentaDePac cuenta) => CuentaDePac.ContextoDelSecreto(empresaActual.EmpresaId!.Value, cuenta.Id);
}
