using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Zurqen.Nucleo.Aplicacion.Comun;
using Zurqen.Nucleo.Aplicacion.Series;
using Zurqen.Nucleo.Endpoints.Comun;

namespace Zurqen.Nucleo.Endpoints;

/// <summary>Rutas de series de folios: solo traducen HTTP a casos de uso y de regreso.</summary>
internal static class SeriesEndpoints
{
    public static void MapearSeries(this IEndpointRouteBuilder rutas)
    {
        var g = rutas.MapGroup("/series").WithTags("Series");

        g.MapGet("/", async (
                string? cursor,
                int? limite,
                IManejador<ListarSeries, Pagina<SerieDto>> manejador,
                CancellationToken ct) =>
            (await manejador.ManejarAsync(new ListarSeries(cursor, limite), ct)).AHttp(TypedResults.Ok))
            .WithName("ListarSeries")
            .Produces<Pagina<SerieDto>>()
            .ProducesValidationProblem();

        g.MapGet("/{id:guid}", async (
                Guid id,
                IManejador<ObtenerSerie, SerieDto> manejador,
                CancellationToken ct) =>
            (await manejador.ManejarAsync(new ObtenerSerie(id), ct)).AHttp(TypedResults.Ok))
            .WithName("ObtenerSerie")
            .Produces<SerieDto>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        g.MapPost("/", async (
                CrearSerie comando,
                IManejador<CrearSerie, SerieDto> manejador,
                HttpContext http,
                CancellationToken ct) =>
            (await manejador.ManejarAsync(comando, ct)).AHttp(serie =>
                TypedResults.Created($"{http.Request.Path.Value!.TrimEnd('/')}/{serie.Id}", serie)))
            .WithName("CrearSerie")
            .Produces<SerieDto>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status409Conflict);
    }
}
