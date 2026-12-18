using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio.CatalogosSat;
using Zurqen.Compartido.Dominio;
using Zurqen.Fiscal.Dominio.Catalogos;

namespace Zurqen.Fiscal.Aplicacion.Catalogos;

/// <summary>Lectura de los catálogos con el rol de la aplicación.</summary>
public interface IConsultaDeCatalogos
{
    /// <summary>
    /// Las filas del catálogo vigentes en <paramref name="vigentesAl"/> (todas si es null) cuyo texto de búsqueda contiene
    /// cada una de las <paramref name="palabras"/>, en el orden en que se importaron.
    /// </summary>
    Task<IReadOnlyList<ClaveDeCatalogo>> ListarAsync(
        CatalogoSat catalogo,
        IReadOnlyList<string> palabras,
        DateOnly? vigentesAl,
        SolicitudDePagina pagina,
        CancellationToken ct);

    /// <summary>Las filas con esa clave, vigentes en esa fecha.</summary>
    Task<IReadOnlyList<ClaveDeCatalogo>> ObtenerVigentesAsync(
        CatalogoSat catalogo, string clave, DateOnly fecha, CancellationToken ct);
}

/// <param name="Buscar">Palabras que deben aparecer en la clave, la descripción o las palabras similares.</param>
/// <param name="VigentesAl">Fecha de vigencia; sin ella, hoy en el centro de México.</param>
/// <param name="Todas">Incluye las que no están vigentes.</param>
public sealed record ListarClavesSat(
    CatalogoSat Catalogo,
    string? Buscar,
    DateOnly? VigentesAl,
    bool Todas,
    string? Cursor,
    int? Limite);

/// <summary>RF-FIS-01: consulta paginada de un catálogo del SAT, con búsqueda por clave o descripción.</summary>
public sealed class ListarClavesSatManejador(IConsultaDeCatalogos consulta, TimeProvider reloj)
    : IManejador<ListarClavesSat, Pagina<ClaveSat>>
{
    public const int LargoMaximoDeBusqueda = 100;

    public async Task<Resultado<Pagina<ClaveSat>>> ManejarAsync(ListarClavesSat solicitud, CancellationToken ct)
    {
        var pagina = SolicitudDePagina.Crear(solicitud.Cursor, solicitud.Limite);
        var errorDeBusqueda = solicitud.Buscar?.Length > LargoMaximoDeBusqueda
            ? ErrorDeValidacion.EnCampo("buscar", $"La búsqueda no puede pasar de {LargoMaximoDeBusqueda} caracteres.")
            : null;
        var errorDeVigencia = solicitud.Todas && solicitud.VigentesAl is not null
            ? ErrorDeValidacion.EnCampo("vigentesAl", "Pide las vigentes en una fecha o todas, no las dos cosas.")
            : null;
        if (ErrorDeValidacion.Unir(pagina.Error, errorDeBusqueda, errorDeVigencia) is { } error)
        {
            return error;
        }

        var vigentesAl = solicitud.Todas ? (DateOnly?)null : solicitud.VigentesAl ?? FechaDeMexico.Hoy(reloj);
        var leidas = await consulta.ListarAsync(
            solicitud.Catalogo, TextoDeBusqueda.Palabras(solicitud.Buscar), vigentesAl, pagina.Valor, ct);
        return Pagina.Crear(leidas, pagina.Valor, c => c.AClaveSat());
    }
}

/// <summary>La fecha de hoy en el centro de México, que es la que usan los catálogos para la vigencia.</summary>
public static class FechaDeMexico
{
    // static readonly a propósito: leer la zona horaria del sistema es caro y no tiene textos que mutar.
    private static readonly TimeZoneInfo Centro = TimeZoneInfo.FindSystemTimeZoneById("America/Mexico_City");

    public static DateOnly Hoy(TimeProvider reloj) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(reloj.GetUtcNow(), Centro).DateTime);
}
