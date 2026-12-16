using System.Text;

namespace Zurqen.Nucleo.Aplicacion.SegundoFactor;

/// <summary>Lo que escribe la persona en el campo del código, ya limpio.</summary>
public static class CodigoDeAutenticador
{
    public const int Digitos = 6;

    /// <summary>Los 6 dígitos sin espacios (las apps los muestran como <c>123 456</c>), o null si no son 6 dígitos.</summary>
    public static string? Normalizar(string? texto)
    {
        var limpio = new StringBuilder();
        foreach (var c in texto ?? string.Empty)
        {
            if (char.IsAsciiDigit(c))
            {
                limpio.Append(c);
            }
            else if (!char.IsWhiteSpace(c))
            {
                return null;
            }
        }

        return limpio.Length == Digitos ? limpio.ToString() : null;
    }

    /// <summary>
    /// URI <c>otpauth://</c> que el navegador dibuja como QR (S1, D6). La etiqueta es el correo, para distinguir la
    /// cuenta en la app si la persona tiene varias.
    /// </summary>
    public static string Uri(string correo, string claveParaLaApp) =>
        $"otpauth://totp/ZURQEN:{System.Uri.EscapeDataString(correo)}?secret={claveParaLaApp}"
        + $"&issuer=ZURQEN&algorithm=SHA1&digits={Digitos}&period=30";
}
