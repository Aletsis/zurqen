using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio.CatalogosSat;
using Zurqen.Compartido.Endpoints;
using Zurqen.Fiscal.Aplicacion.Catalogos;
using Zurqen.Fiscal.Contratos.Permisos;

namespace Zurqen.Fiscal.Endpoints;

/// <summary>Consulta de los catálogos del SAT (RF-FIS-01): solo traduce HTTP al caso de uso y de regreso.</summary>
internal static class CatalogosEndpoints
{
    public static void MapearCatalogos(this IEndpointRouteBuilder rutas)
    {
        rutas.MapGet("/catalogos/{catalogo}", async (
                CatalogoSat catalogo,
                string? buscar,
                DateOnly? vigentesAl,
                bool? todas,
                string? cursor,
                int? limite,
                IManejador<ListarClavesSat, Pagina<ClaveSat>> manejador,
                CancellationToken ct) =>
            (await manejador.ManejarAsync(
                new ListarClavesSat(catalogo, buscar, vigentesAl, todas ?? false, cursor, limite), ct))
            .AHttp(TypedResults.Ok))
            .WithTags("Catálogos del SAT")
            .WithName("ListarClavesSat")
            .WithSummary("Claves de un catálogo del SAT, vigentes hoy salvo que se pida otra fecha o todas.")
            .RequerirPermiso(PermisoFiscal.VerCatalogosSat)
            .Produces<Pagina<ClaveSat>>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        rutas.MapGet("/catalogos/{catalogo}/sugerencias", async (
                CatalogoSat catalogo,
                string? buscar,
                IManejador<SugerirClavesSat, IReadOnlyList<ClaveSat>> manejador,
                CancellationToken ct) =>
            (await manejador.ManejarAsync(new SugerirClavesSat(catalogo, buscar), ct)).AHttp(TypedResults.Ok))
            .WithTags("Catálogos del SAT")
            .WithName("SugerirClavesSat")
            .WithSummary("Las 20 claves vigentes hoy que más se parecen a lo que se busca, la más parecida primero.")
            .WithDescription(
                "buscar: una clave o palabras de la descripción o de las palabras similares, sin importar acentos ni "
                + "mayúsculas. Primero va la que tiene esa clave y después las que empiezan así.")
            .RequerirPermiso(PermisoFiscal.VerCatalogosSat)
            .Produces<IReadOnlyList<ClaveSat>>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);
    }
}
