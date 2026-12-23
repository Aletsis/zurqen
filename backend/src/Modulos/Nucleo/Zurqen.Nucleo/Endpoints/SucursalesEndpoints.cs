using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Endpoints;
using Zurqen.Nucleo.Aplicacion.Sucursales;
using Zurqen.Nucleo.Contratos.Permisos;

namespace Zurqen.Nucleo.Endpoints;

/// <summary>RF-NUC-14: las sucursales de la empresa activa (Configuración › Sucursales).</summary>
internal static class SucursalesEndpoints
{
    public static void MapearSucursales(this IEndpointRouteBuilder rutas)
    {
        var g = rutas.MapGroup("/sucursales").WithTags("Sucursales");
        // Cada serie es de una sucursal: quien las administra necesita la lista (RF-NUC-09).
        var lectura = g.MapGroup("/")
            .RequerirAlgunPermiso(PermisoDelNucleo.ConfigurarEmpresa, PermisoDelNucleo.AdministrarSeries);
        var escritura = g.MapGroup("/").RequerirPermiso(PermisoDelNucleo.ConfigurarEmpresa);

        lectura.MapGet("/", async (
                string? cursor,
                int? limite,
                IManejador<ListarSucursales, Pagina<SucursalDto>> manejador,
                CancellationToken ct) =>
            (await manejador.ManejarAsync(new ListarSucursales(cursor, limite), ct)).AHttp(TypedResults.Ok))
            .WithName("ListarSucursales")
            .WithSummary("Sucursales de la empresa activa, activas o no, en orden de alta.")
            .Produces<Pagina<SucursalDto>>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        escritura.MapPost("/", async (
                CrearSucursal comando, IManejador<CrearSucursal, SucursalDto> manejador, CancellationToken ct) =>
            (await manejador.ManejarAsync(comando, ct)).AHttp(s => TypedResults.Created((string?)null, s)))
            .WithName("CrearSucursal")
            .WithSummary("Da de alta una sucursal en la empresa activa.")
            .WithDescription(
                "La clave se guarda en mayúsculas y es única en la empresa (409). La dirección va completa y su "
                + "código postal, el de expedición, debe estar vigente en el catálogo del SAT (400 en direccion.<campo>). Queda en la bitácora.")
            .Produces<SucursalDto>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status409Conflict);

        escritura.MapPut("/{id:guid}", async (
                Guid id,
                CambiosDeSucursal datos,
                IManejador<EditarSucursal, SucursalDto> manejador,
                CancellationToken ct) =>
            (await manejador.ManejarAsync(new EditarSucursal(id, datos), ct)).AHttp(TypedResults.Ok))
            .WithName("EditarSucursal")
            .WithSummary("Cambia la clave, el nombre o la dirección de una sucursal.")
            .WithDescription("Con las mismas reglas del alta. Si cambia, queda en la bitácora con antes y después.")
            .Produces<SucursalDto>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        escritura.MapPost("/{id:guid}/desactivar", async (
                Guid id, IManejador<CambiarEstadoDeSucursal, SucursalDto> manejador, CancellationToken ct) =>
            (await manejador.ManejarAsync(new CambiarEstadoDeSucursal(id, false), ct)).AHttp(TypedResults.Ok))
            .WithName("DesactivarSucursal")
            .WithSummary("Desactiva una sucursal; sus datos se conservan.")
            .WithDescription("Se niega si es la única activa (422). Si cambia, queda en la bitácora.")
            .Produces<SucursalDto>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        escritura.MapPost("/{id:guid}/activar", async (
                Guid id, IManejador<CambiarEstadoDeSucursal, SucursalDto> manejador, CancellationToken ct) =>
            (await manejador.ManejarAsync(new CambiarEstadoDeSucursal(id, true), ct)).AHttp(TypedResults.Ok))
            .WithName("ActivarSucursal")
            .WithSummary("Vuelve a activar una sucursal desactivada.")
            .WithDescription("Si cambia, queda en la bitácora.")
            .Produces<SucursalDto>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);
    }
}
