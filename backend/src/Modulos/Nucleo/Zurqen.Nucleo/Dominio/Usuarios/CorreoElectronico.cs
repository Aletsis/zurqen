using System.Text.RegularExpressions;
using Zurqen.Compartido.Dominio;

namespace Zurqen.Nucleo.Dominio.Usuarios;

/// <summary>
/// Correo con el que una persona inicia sesión. Se guarda sin espacios en los extremos y en minúsculas, así que
/// <c>Ana@Ejemplo.MX</c> y <c>ana@ejemplo.mx</c> son la misma cuenta.
/// </summary>
public sealed partial record CorreoElectronico
{
    /// <summary>Máximo de una dirección de correo (RFC 5321).</summary>
    public const int LongitudMaxima = 254;

    private CorreoElectronico(string valor) => Valor = valor;

    public string Valor { get; }

    public static Resultado<CorreoElectronico> Crear(string? texto)
    {
        var normalizado = Normalizar(texto);
        if (normalizado.Length is 0 or > LongitudMaxima || !Forma().IsMatch(normalizado))
        {
            return ErrorDeValidacion.EnCampo("correo", "Escribe un correo válido, por ejemplo ana@empresa.mx.");
        }

        return new CorreoElectronico(normalizado);
    }

    /// <summary>Sin espacios en los extremos y en minúsculas: la forma en que se guarda y se busca.</summary>
    public static string Normalizar(string? texto) => texto?.Trim().ToLowerInvariant() ?? string.Empty;

    /// <summary>Reconstruye un correo ya validado que viene de la base de datos.</summary>
    internal static CorreoElectronico Reconstituir(string valor) => new(valor);

    public override string ToString() => Valor;

    [GeneratedRegex(@"^[^@\s]+@[^@\s]+\.[^@\s]+$")]
    private static partial Regex Forma();
}
