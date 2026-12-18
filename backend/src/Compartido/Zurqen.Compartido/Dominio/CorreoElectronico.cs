using System.Text.RegularExpressions;

namespace Zurqen.Compartido.Dominio;

/// <summary>
/// Correo de una persona que inicia sesión o de un cliente. Se guarda sin espacios en los extremos y en minúsculas, así
/// que <c>Ana@Ejemplo.MX</c> y <c>ana@ejemplo.mx</c> son el mismo.
/// </summary>
public sealed partial record CorreoElectronico
{
    /// <summary>Máximo de una dirección de correo (RFC 5321).</summary>
    public const int LongitudMaxima = 254;

    private CorreoElectronico(string valor) => Valor = valor;

    public string Valor { get; }

    /// <param name="campo">Campo de la petición al que se le atribuye el error.</param>
    public static Resultado<CorreoElectronico> Crear(string? texto, string campo = "correo")
    {
        var normalizado = Normalizar(texto);
        if (normalizado.Length is 0 or > LongitudMaxima || !Forma().IsMatch(normalizado))
        {
            return ErrorDeValidacion.EnCampo(campo, "Escribe un correo válido, por ejemplo ana@empresa.mx.");
        }

        return new CorreoElectronico(normalizado);
    }

    /// <summary>Sin espacios en los extremos y en minúsculas: la forma en que se guarda y se busca.</summary>
    public static string Normalizar(string? texto) => texto?.Trim().ToLowerInvariant() ?? string.Empty;

    /// <summary>Reconstruye un correo ya validado que viene de la base de datos.</summary>
    public static CorreoElectronico Reconstituir(string valor) => new(valor);

    public override string ToString() => Valor;

    [GeneratedRegex(@"^[^@\s]+@[^@\s]+\.[^@\s]+$")]
    private static partial Regex Forma();
}
