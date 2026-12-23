using Zurqen.Compartido.Dominio;

namespace Zurqen.Nucleo.Contratos.Certificados;

/// <summary>Lo que el CSD agrega a un CFDI. Todo es público.</summary>
/// <param name="NumeroDeCertificado">20 dígitos; es NoCertificado en el CFDI.</param>
/// <param name="Certificado">El <c>.cer</c> en Base64.</param>
/// <param name="Sello">La firma de la cadena original, en Base64.</param>
public sealed record SelloDeCsd(string NumeroDeCertificado, string Certificado, string Sello);

/// <summary>Sella los CFDI de la empresa activa (S3, D5). La llave privada no sale del Núcleo (RNF-SEG-03).</summary>
public interface ISelladorConCsd
{
    /// <summary>Firma con SHA-256 y el CSD activo.</summary>
    /// <param name="cadenaOriginal">
    /// La cadena original del CFDI, a partir del número del certificado que lo va a sellar: el número es parte de ella.
    /// </param>
    /// <returns><see cref="ErrorDeRegla"/> si la empresa no tiene CSD, ya venció o es de otro RFC.</returns>
    Task<Resultado<SelloDeCsd>> SellarAsync(Func<string, string> cadenaOriginal, CancellationToken ct);
}
