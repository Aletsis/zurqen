using Zurqen.Compartido.Dominio;

namespace Zurqen.Compartido.Aplicacion;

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
        where TEntidad : Entidad =>
        Crear(leidos, solicitud, e => e.Id, convertir);

    /// <summary>
    /// Igual que <see cref="Crear{TEntidad, TDto}(IReadOnlyList{TEntidad}, SolicitudDePagina, Func{TEntidad, TDto})"/>,
    /// para lecturas que no son entidades (por ejemplo, una entidad con datos de otra tabla): <paramref name="id"/>
    /// indica el id por el que se pagina.
    /// </summary>
    public static Pagina<TDto> Crear<TLeido, TDto>(
        IReadOnlyList<TLeido> leidos,
        SolicitudDePagina solicitud,
        Func<TLeido, Guid> id,
        Func<TLeido, TDto> convertir)
    {
        var hayMas = leidos.Count > solicitud.Limite;
        var entregados = hayMas ? leidos.Take(solicitud.Limite).ToList() : leidos;
        var cursor = hayMas ? CursorDePagina.Codificar(id(entregados[^1])) : null;
        return new Pagina<TDto>(entregados.Select(convertir).ToList(), cursor);
    }
}
