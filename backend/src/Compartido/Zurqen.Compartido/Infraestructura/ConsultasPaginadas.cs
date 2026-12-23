using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio;

namespace Zurqen.Compartido.Infraestructura;

public static class ConsultasPaginadas
{
    /// <summary>Aplica la paginación por cursor (keyset) sobre el id, que en UUID v7 sigue el orden de alta.</summary>
    public static IQueryable<T> Paginar<T>(this IQueryable<T> consulta, SolicitudDePagina pagina)
        where T : Entidad
    {
        if (pagina.DespuesDe is { } despuesDe)
        {
            consulta = consulta.Where(e => e.Id > despuesDe);
        }

        return consulta.OrderBy(e => e.Id).Take(pagina.CantidadALeer);
    }

    /// <summary>Igual que <see cref="Paginar{T}"/>, pero de lo más reciente a lo más antiguo.</summary>
    public static IQueryable<T> PaginarDesdeLaMasReciente<T>(this IQueryable<T> consulta, SolicitudDePagina pagina)
        where T : Entidad
    {
        if (pagina.DespuesDe is { } despuesDe)
        {
            consulta = consulta.Where(e => e.Id < despuesDe);
        }

        return consulta.OrderByDescending(e => e.Id).Take(pagina.CantidadALeer);
    }
}
