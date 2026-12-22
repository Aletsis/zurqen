using System.Globalization;
using System.Text.RegularExpressions;

namespace Zurqen.Compartido.Dominio;

/// <summary>
/// Los montos viajan en JSON como texto ("1234.50"): un número de JSON pasa por <c>double</c> en el navegador y puede
/// perder centavos.
/// </summary>
public static partial class MontoEnTexto
{
    /// <summary>
    /// El monto que se capturó, con o sin comas de miles bien puestas ("1,234.50"); null si no es un monto o no cabe en
    /// esos <paramref name="enteros"/> y <paramref name="decimales"/>. "1,5" no se acepta: no se sabe si son 1.5 o 15.
    /// </summary>
    public static decimal? Leer(string? texto, int enteros, int decimales)
    {
        var partes = Forma().Match(texto?.Trim() ?? string.Empty);
        if (!partes.Success)
        {
            return null;
        }

        var entero = partes.Groups["entero"].Value.Replace(",", "").TrimStart('0');
        var decimal_ = partes.Groups["decimal"].Value;
        return entero.Length > enteros || decimal_.Length > decimales
            ? null
            : decimal.Parse($"0{entero}.{decimal_}0", NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture);
    }

    /// <summary>Sin comas, con dos decimales o los que hagan falta hasta seis: "1234.50", "0.123456".</summary>
    public static string Escribir(decimal monto) => monto.ToString("0.00####", CultureInfo.InvariantCulture);

    [GeneratedRegex(@"\A(?<entero>[0-9]+|[0-9]{1,3}(,[0-9]{3})+)(\.(?<decimal>[0-9]+))?\z", RegexOptions.CultureInvariant)]
    private static partial Regex Forma();
}
