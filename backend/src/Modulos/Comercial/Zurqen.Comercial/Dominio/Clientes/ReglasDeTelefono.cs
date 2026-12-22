using Zurqen.Compartido.Dominio;

namespace Zurqen.Comercial.Dominio.Clientes;

/// <summary>Los teléfonos de Comercial: 10 dígitos, sin la lada de México.</summary>
public static class ReglasDeTelefono
{
    public const int Digitos = 10;

    /// <summary>
    /// Los dígitos, sin los espacios, guiones, puntos y paréntesis con que se suele escribir, ni la lada +52; null si no se
    /// capturó. Si no son 10 dígitos, el error va en <paramref name="campo"/>.
    /// </summary>
    public static (string? Digitos, ErrorDeValidacion? Error) Revisar(string? telefono, string campo)
    {
        var limpio = string.Concat((telefono ?? string.Empty).Where(c => !char.IsWhiteSpace(c) && !"-.()".Contains(c)));
        var digitos = limpio.Length == 0 ? null : limpio.StartsWith("+52", StringComparison.Ordinal) ? limpio[3..] : limpio;
        return digitos is not null && (digitos.Length != Digitos || !digitos.All(char.IsAsciiDigit))
            ? (digitos, ErrorDeValidacion.EnCampo(campo, "El teléfono debe tener 10 dígitos."))
            : (digitos, null);
    }
}
