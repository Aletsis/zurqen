using Zurqen.Nucleo.Dominio.Comun;

namespace Zurqen.Nucleo.Dominio.Series;

/// <summary>
/// Prefijo que se imprime antes del folio (por ejemplo COT, A, NC). Siempre en mayúsculas,
/// sin espacios en los extremos y con hasta 25 caracteres, el máximo del atributo Serie del CFDI.
/// </summary>
public sealed record Prefijo
{
    public const int LongitudMaxima = 25;

    private Prefijo(string valor) => Valor = valor;

    public string Valor { get; }

    public static Resultado<Prefijo> Crear(string? texto)
    {
        var normalizado = texto?.Trim().ToUpperInvariant() ?? string.Empty;
        if (normalizado.Length is 0 or > LongitudMaxima)
        {
            return ErrorDeValidacion.EnCampo(
                "prefijo", $"El prefijo es obligatorio y admite hasta {LongitudMaxima} caracteres.");
        }

        if (normalizado.Contains('|'))
        {
            return ErrorDeValidacion.EnCampo("prefijo", "El prefijo no puede contener el carácter |.");
        }

        return new Prefijo(normalizado);
    }

    /// <summary>Reconstruye un prefijo ya validado que viene de la base de datos.</summary>
    internal static Prefijo Reconstituir(string valor) => new(valor);

    public override string ToString() => Valor;
}
