using System.Text.RegularExpressions;
using Zurqen.Compartido.Dominio;

namespace Zurqen.Nucleo.Dominio.Usuarios;

/// <summary>
/// Número de empleado de una persona en una empresa (RF-NUC-11): hasta 20 letras, números o guiones, guardado en
/// mayúsculas para que <c>e-01</c> y <c>E-01</c> sean el mismo. Es único dentro de la empresa, contando a las personas
/// desactivadas, para que un número no se reasigne.
/// </summary>
public sealed partial record NumeroDeEmpleado
{
    public const int LongitudMaxima = 20;

    public const string Campo = "numeroDeEmpleado";

    private NumeroDeEmpleado(string valor) => Valor = valor;

    public string Valor { get; }

    /// <summary>
    /// Un texto vacío es "sin número" (null). <paramref name="obligatorio"/>: la empresa lo exige (400 si falta).
    /// </summary>
    public static Resultado<NumeroDeEmpleado?> Crear(string? texto, bool obligatorio)
    {
        var normalizado = texto?.Trim().ToUpperInvariant() ?? string.Empty;
        if (normalizado.Length == 0)
        {
            return obligatorio
                ? ErrorDeValidacion.EnCampo(Campo, MensajesDeUsuarios.NumeroDeEmpleadoObligatorio)
                : Resultado<NumeroDeEmpleado?>.Exito(null);
        }

        return Forma().IsMatch(normalizado)
            ? new NumeroDeEmpleado(normalizado)
            : ErrorDeValidacion.EnCampo(Campo, MensajesDeUsuarios.NumeroDeEmpleadoInvalido);
    }

    /// <summary>Reconstruye un número ya validado que viene de la base de datos.</summary>
    internal static NumeroDeEmpleado Reconstituir(string valor) => new(valor);

    public override string ToString() => Valor;

    [GeneratedRegex("^[A-Z0-9-]{1,20}$")]
    private static partial Regex Forma();
}
