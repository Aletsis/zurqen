using Zurqen.Nucleo.Dominio.Comun;

namespace Zurqen.Nucleo.Aplicacion.Comun;

/// <summary>Una página de resultados y el cursor de la siguiente (null si es la última).</summary>
public sealed record Pagina<T>(IReadOnlyList<T> Elementos, string? SiguienteCursor);

public static class Pagina
{
    /// <summary>
    /// Arma la página a partir de lo leído con <see cref="SolicitudDePagina.CantidadALeer"/>:
    /// si sobró un elemento, hay otra página y el cursor apunta al último entregado.
    /// </summary>
    public static Pagina<TDto> Crear<TEntidad, TDto>(
        IReadOnlyList<TEntidad> leidos,
        SolicitudDePagina solicitud,
        Func<TEntidad, TDto> convertir)
        where TEntidad : Entidad
    {
        var hayMas = leidos.Count > solicitud.Limite;
        var entregados = hayMas ? leidos.Take(solicitud.Limite).ToList() : leidos;
        var cursor = hayMas ? CursorDePagina.Codificar(entregados[^1].Id) : null;
        return new Pagina<TDto>(entregados.Select(convertir).ToList(), cursor);
    }
}
