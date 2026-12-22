using Microsoft.EntityFrameworkCore;
using Zurqen.Compartido.Dominio;

namespace Zurqen.Compartido.Infraestructura;

public static class ConsultasConBusqueda
{
    /// <summary>Solo lo que contiene cada una de las <paramref name="palabras"/> (<see cref="TextoDeBusqueda.Palabras"/>).</summary>
    public static IQueryable<T> ConPalabras<T>(this IQueryable<T> consulta, IReadOnlyList<string> palabras)
        where T : class, IConBusqueda
    {
        foreach (var palabra in palabras)
        {
            var patron = $"%{Escapar(palabra)}%";
            consulta = consulta.Where(e => EF.Functions.Like(e.Busqueda, patron, @"\"));
        }

        return consulta;
    }

    /// <summary>
    /// Lo que se busca es texto literal: % no es comodín. El _ no hace falta escaparlo: la búsqueda normalizada lo
    /// convierte en espacio (<see cref="TextoDeBusqueda"/>).
    /// </summary>
    private static string Escapar(string palabra) =>
        palabra.Replace(@"\", @"\\").Replace("%", @"\%");
}
