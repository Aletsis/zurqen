using Zurqen.Compartido.Dominio;

namespace Zurqen.Compartido.Aplicacion.Cifrado;

/// <summary>Cifra lo que nunca debe quedar en claro en la base: el CSD, la e.firma y sus contraseñas (RNF-SEG-03).</summary>
public interface ICifradorDeSecretos
{
    /// <param name="claro">El secreto.</param>
    /// <param name="contexto">
    /// De quién es y qué es. No se guarda: hay que dar el mismo para descifrar, así un secreto copiado a otra fila o a
    /// otra empresa no se puede abrir.
    /// </param>
    SecretoCifrado Cifrar(ReadOnlySpan<byte> claro, string contexto);

    /// <summary>
    /// Regresa el secreto; quien lo pide lo borra de la memoria al terminar. Lanza <c>CryptographicException</c> si el
    /// contexto es otro o si alguien lo modificó.
    /// </summary>
    byte[] Descifrar(SecretoCifrado secreto, string contexto);
}
