using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Endpoints;
using Zurqen.Nucleo.Aplicacion.Series;
using Zurqen.Nucleo.Contratos.Permisos;

namespace Zurqen.Nucleo.Endpoints;

/// <summary>RF-NUC-09: las series de folios de cada sucursal (Configuración › Series).</summary>
internal static class SeriesEndpoints
{
    public static void MapearSeries(this IEndpointRouteBuilder rutas)
    {
        // RF-NUC-03: todas las rutas de series exigen AdministrarSeries.
        var g = rutas.MapGroup("/series").WithTags("Series")
            .RequerirPermiso(PermisoDelNucleo.AdministrarSeries);

        g.MapGet("/", async (
                Guid? sucursalId,
                string? cursor,
                int? limite,
                IManejador<ListarSeries, Pagina<SerieDto>> manejador,
                CancellationToken ct) =>
            (await manejador.ManejarAsync(new ListarSeries(sucursalId, cursor, limite), ct)).AHttp(TypedResults.Ok))
            .WithName("ListarSeries")
            .WithSummary("Series de la empresa activa, activas o no, en orden de alta; de una sucursal si se indica.")
            .Produces<Pagina<SerieDto>>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        g.MapGet("/{id:guid}", async (
                Guid id,
                IManejador<ObtenerSerie, SerieDto> manejador,
                CancellationToken ct) =>
            (await manejador.ManejarAsync(new ObtenerSerie(id), ct)).AHttp(TypedResults.Ok))
            .WithName("ObtenerSerie")
            .WithSummary("Una serie de la empresa activa.")
            .Produces<SerieDto>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);

        g.MapPost("/", async (
                CrearSerie comando,
                IManejador<CrearSerie, SerieDto> manejador,
                HttpContext http,
                CancellationToken ct) =>
            (await manejador.ManejarAsync(comando, ct)).AHttp(serie =>
                TypedResults.Created($"{http.Request.Path.Value!.TrimEnd('/')}/{serie.Id}", serie)))
            .WithName("CrearSerie")
            .WithSummary("Da de alta una serie en una sucursal; empieza en el folio 1.")
            .WithDescription(
                "El prefijo se guarda en mayúsculas y es único en la empresa por tipo de documento (409). La primera activa "
                + "de su tipo en la sucursal queda como predeterminada. Se niega si la sucursal está desactivada (422). "
                + "Queda en la bitácora.")
            .Produces<SerieDto>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        g.MapPut("/{id:guid}", async (
                Guid id,
                CambiosDeSerie datos,
                IManejador<EditarSerie, SerieDto> manejador,
                CancellationToken ct) =>
            (await manejador.ManejarAsync(new EditarSerie(id, datos), ct)).AHttp(TypedResults.Ok))
            .WithName("EditarSerie")
            .WithSummary("Cambia el prefijo de una serie sin folios tomados.")
            .WithDescription(
                "Con las mismas reglas del alta. Si ya se tomó un folio, se niega (422). Si cambia, queda en la bitácora.")
            .Produces<SerieDto>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        g.MapPost("/{id:guid}/predeterminada", async (
                Guid id, IManejador<ElegirSeriePredeterminada, SerieDto> manejador, CancellationToken ct) =>
            (await manejador.ManejarAsync(new ElegirSeriePredeterminada(id), ct)).AHttp(TypedResults.Ok))
            .WithName("ElegirSeriePredeterminada")
            .WithSummary("La hace predeterminada para su tipo de documento en su sucursal; la anterior deja de serlo.")
            .WithDescription("Se niega si está desactivada (422). Si cambia, queda en la bitácora.")
            .Produces<SerieDto>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        g.MapPost("/{id:guid}/desactivar", async (
                Guid id, IManejador<CambiarEstadoDeSerie, SerieDto> manejador, CancellationToken ct) =>
            (await manejador.ManejarAsync(new CambiarEstadoDeSerie(id, false), ct)).AHttp(TypedResults.Ok))
            .WithName("DesactivarSerie")
            .WithSummary("Desactiva una serie: deja de dar folios y conserva los que ya dio.")
            .WithDescription(
                "Se niega si es la predeterminada y hay otra activa de su tipo en la sucursal (422). Si cambia, queda en la "
                + "bitácora.")
            .Produces<SerieDto>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        g.MapPost("/{id:guid}/activar", async (
                Guid id, IManejador<CambiarEstadoDeSerie, SerieDto> manejador, CancellationToken ct) =>
            (await manejador.ManejarAsync(new CambiarEstadoDeSerie(id, true), ct)).AHttp(TypedResults.Ok))
            .WithName("ActivarSerie")
            .WithSummary("Vuelve a activar una serie, que sigue en el folio donde se quedó.")
            .WithDescription(
                "Si la sucursal no tiene otra activa de su tipo, queda como predeterminada. Si cambia, queda en la bitácora.")
            .Produces<SerieDto>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);
    }
}
