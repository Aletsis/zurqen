using System.Globalization;
using Zurqen.Compartido.Dominio;

namespace Zurqen.Fiscal.Dominio.Catalogos;

/// <summary>El archivo no tiene la forma que se espera; el intérprete lo convierte en un error de validación.</summary>
internal sealed class FormatoDelArchivoException(string mensaje) : Exception(mensaje);

/// <summary>
/// Una fila de datos de una hoja, con sus columnas por nombre (el encabezado normalizado con
/// <see cref="TextoDeBusqueda"/>). Excel guarda muchas claves como número, así que aquí se convierten a texto y se
/// completan los ceros a la izquierda.
/// </summary>
internal sealed class FilaDeCatalogo(string hoja, int numero, object?[] celdas, IReadOnlyDictionary<string, int> columnas)
{
    public string Ubicacion => $"hoja {hoja}, fila {numero}";

    public bool TieneColumna(string columna) => columnas.ContainsKey(columna);

    /// <summary>El texto de la celda sin espacios sobrantes; null si está vacía.</summary>
    public string? Texto(string columna) => ComoTexto(Celda(columna));

    public string TextoObligatorio(string columna) =>
        Texto(columna) ?? throw new FormatoDelArchivoException($"Falta {columna} en la {Ubicacion}.");

    /// <summary>
    /// La clave de la fila, con ceros a la izquierda hasta <paramref name="ancho"/> si es numérica (Excel guarda
    /// "01" como 1). Null si la celda está vacía.
    /// </summary>
    public string? Clave(string columna, int? ancho = null)
    {
        var texto = Texto(columna);
        if (texto is null || ancho is not { } digitos || texto.Length >= digitos || !texto.All(char.IsAsciiDigit))
        {
            return texto;
        }

        return texto.PadLeft(digitos, '0');
    }

    /// <summary>"Sí" o "Si" es <c>true</c> y "No" es <c>false</c>; cualquier otro valor es un error del archivo.</summary>
    public string SiNo(string columna) =>
        TextoDeBusqueda.Normalizar(Texto(columna)) switch
        {
            "si" => "true",
            "no" => "false",
            _ => throw new FormatoDelArchivoException(
                $"Se esperaba Sí o No en {columna} y llegó \"{Texto(columna)}\" ({Ubicacion})."),
        };

    /// <summary>El número de la celda con seis decimales, como los escribe el CFDI; null si está vacía.</summary>
    public string? Decimal6(string columna) =>
        Celda(columna) switch
        {
            null => null,
            double d => ((decimal)d).ToString("0.000000", CultureInfo.InvariantCulture),
            string s when decimal.TryParse(s.Trim(), NumberStyles.Number, CultureInfo.InvariantCulture, out var n) =>
                n.ToString("0.000000", CultureInfo.InvariantCulture),
            string s when string.IsNullOrWhiteSpace(s) => null,
            var otro => throw new FormatoDelArchivoException(
                $"Se esperaba un número en {columna} y llegó \"{otro}\" ({Ubicacion})."),
        };

    /// <summary>La fecha de la primera columna cuyo nombre contiene todas las <paramref name="partes"/>.</summary>
    public DateOnly? FechaDe(params string[] partes)
    {
        var columna = columnas.Keys.FirstOrDefault(c => partes.All(p => c.Replace(" ", "").Contains(p)));
        return columna is null ? null : Fecha(Celda(columna), Ubicacion);
    }

    public static DateOnly? Fecha(object? celda, string ubicacion) =>
        celda switch
        {
            null => null,
            DateTime d => DateOnly.FromDateTime(d),
            double d when d == 0 => null,
            string s when string.IsNullOrWhiteSpace(s) || s.Trim() == "0" => null,
            string s when DateOnly.TryParseExact(
                s.Trim(), ["dd/MM/yyyy", "d/M/yyyy", "yyyy-MM-dd"], CultureInfo.InvariantCulture, DateTimeStyles.None,
                out var fecha) => fecha,
            var otro => throw new FormatoDelArchivoException($"\"{otro}\" no es una fecha ({ubicacion})."),
        };

    public static string? ComoTexto(object? celda) =>
        celda switch
        {
            null => null,
            double d when d == Math.Floor(d) && Math.Abs(d) < 1e15 => ((long)d).ToString(CultureInfo.InvariantCulture),
            double d => ((decimal)d).ToString(CultureInfo.InvariantCulture),
            DateTime d => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            _ => celda.ToString()?.Trim() is { Length: > 0 } texto ? texto : null,
        };

    private object? Celda(string columna) =>
        columnas.TryGetValue(columna, out var i) && i < celdas.Length ? celdas[i] : null;
}
