using System.Globalization;
using System.Text;

namespace Zurqen.Compartido.Dominio;

/// <summary>
/// Forma en que se comparan los textos que se buscan (catálogos, clientes): minúsculas, sin acentos y con un solo
/// espacio entre palabras. Así "credito" encuentra "Crédito". Se usa al guardar el texto de búsqueda y al leer lo que
/// escribe la persona, y también para reconocer los encabezados del archivo del SAT.
/// </summary>
public static class TextoDeBusqueda
{
    public static string Normalizar(string? texto)
    {
        if (string.IsNullOrWhiteSpace(texto))
        {
            return string.Empty;
        }

        var resultado = new StringBuilder(texto.Length);
        var espacioPendiente = false;
        foreach (var c in texto.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            if (char.IsWhiteSpace(c) || c == '_')
            {
                espacioPendiente = resultado.Length > 0;
                continue;
            }

            if (espacioPendiente)
            {
                resultado.Append(' ');
                espacioPendiente = false;
            }

            resultado.Append(char.ToLowerInvariant(c));
        }

        return resultado.ToString();
    }

    /// <summary>Las palabras de lo que se busca, normalizadas y sin repetir; vacía si no hay nada que buscar.</summary>
    public static IReadOnlyList<string> Palabras(string? busqueda) =>
        Normalizar(busqueda).Split(' ', StringSplitOptions.RemoveEmptyEntries).Distinct().ToList();
}
