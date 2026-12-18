using System.Globalization;
using System.Text.RegularExpressions;

namespace Zurqen.Compartido.Dominio;

/// <summary>
/// Registro Federal de Contribuyentes (RF-NUC-06, RF-COM-01): 3 letras (persona moral) o 4 (persona física), una fecha
/// válida (AAMMDD) y la homoclave de 3 caracteres. Se guarda en mayúsculas y sin espacios en los extremos. No se
/// comprueba el dígito verificador: hay RFC emitidos por el SAT que no lo cumplen.
/// </summary>
public sealed partial record Rfc
{
    public const int LongitudMaxima = 13;

    /// <summary>RFC genérico del público en general.</summary>
    public const string PublicoEnGeneral = "XAXX010101000";

    /// <summary>RFC genérico de los residentes en el extranjero.</summary>
    public const string Extranjero = "XEXX010101000";

    public const string MensajeDeLongitud =
        "El RFC debe tener 12 caracteres (persona moral) o 13 (persona física).";

    public const string MensajeDeFormato =
        "El RFC no tiene un formato válido: son 3 o 4 letras, una fecha (AAMMDD) y 3 caracteres de homoclave, por "
        + "ejemplo ABC010101AB1.";

    private Rfc(string valor) => Valor = valor;

    public string Valor { get; }

    /// <summary>12 caracteres.</summary>
    public bool EsPersonaMoral => Valor.Length == 12;

    /// <summary>13 caracteres; los genéricos también.</summary>
    public bool EsPersonaFisica => !EsPersonaMoral;

    /// <summary>Público en general o extranjero: no identifica a un contribuyente.</summary>
    public bool EsGenerico => Valor is PublicoEnGeneral or Extranjero;

    /// <param name="campo">Campo de la petición al que se le atribuye el error.</param>
    public static Resultado<Rfc> Crear(string? texto, string campo = "rfc")
    {
        var normalizado = texto?.Trim().ToUpperInvariant() ?? string.Empty;
        if (normalizado.Length is not (12 or 13))
        {
            return ErrorDeValidacion.EnCampo(campo, MensajeDeLongitud);
        }

        // Con dos dígitos de año, 00 se lee como 2000, que es bisiesto: así 000229 es válido, como lo emite el SAT.
        return Forma().Match(normalizado) is { Success: true } partes
            && DateOnly.TryParseExact(
                "20" + partes.Groups["fecha"].Value, "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _)
            ? new Rfc(normalizado)
            : ErrorDeValidacion.EnCampo(campo, MensajeDeFormato);
    }

    /// <summary>Reconstruye un RFC ya validado que viene de la base de datos.</summary>
    public static Rfc Reconstituir(string valor) => new(valor);

    public override string ToString() => Valor;

    [GeneratedRegex("^[A-ZÑ&]{3,4}(?<fecha>[0-9]{6})[A-Z0-9]{2}[0-9A]$")]
    private static partial Regex Forma();
}
