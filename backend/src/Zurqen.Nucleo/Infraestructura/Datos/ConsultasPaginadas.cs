using Zurqen.Nucleo.Aplicacion.Comun;
using Zurqen.Nucleo.Dominio.Comun;

namespace Zurqen.Nucleo.Infraestructura.Datos;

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
}
