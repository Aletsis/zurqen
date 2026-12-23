using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Endpoints;
using Zurqen.Nucleo.Aplicacion.Funciones;
using Zurqen.Nucleo.Aplicacion.Permisos;
using Zurqen.Nucleo.Contratos.Permisos;

namespace Zurqen.Nucleo.Endpoints;

/// <summary>RF-NUC-03: la matriz de permisos de la empresa activa (Configuración › Funciones y permisos).</summary>
internal static class PermisosEndpoints
{
    public static void MapearPermisos(this IEndpointRouteBuilder rutas)
    {
        var g = rutas.MapGroup("/permisos").WithTags("Permisos")
            .RequerirPermiso(PermisoDelNucleo.ConfigurarPermisos);

        g.MapGet("/", async (IManejador<ObtenerPermisos, MatrizDePermisosDto> manejador, CancellationToken ct) =>
                (await manejador.ManejarAsync(new ObtenerPermisos(), ct)).AHttp(TypedResults.Ok))
            .WithName("ObtenerPermisos")
            .WithSummary("Funciones de la empresa activa con sus permisos, y el catálogo de permisos.")
            .WithDescription(
                "El catálogo describe cada permiso con su grupo, nombre y descripción. Para cada función y permiso: si "
                + "está concedido, el valor de su plantilla y si tiene candado; también si la función exige segundo "
                + "factor. Requiere el permiso ConfigurarPermisos.")
            .Produces<MatrizDePermisosDto>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        g.MapPut("/", async (
                CambiarPermisos comando,
                IManejador<CambiarPermisos, MatrizDePermisosDto> manejador,
                CancellationToken ct) =>
            (await manejador.ManejarAsync(comando, ct)).AHttp(TypedResults.Ok))
            .WithName("CambiarPermisos")
            .WithSummary("Cambia los permisos y el segundo factor obligatorio de una o varias funciones.")
            .WithDescription(
                "Cada función indicada (por id) queda con exactamente los permisos de la lista; las que no se indican "
                + "no cambian. Quitarle a Dirección un permiso con candado o el segundo factor responde 422. Cada "
                + "cambio queda en la bitácora con antes y después. Regresa la matriz resultante.")
            .Produces<MatrizDePermisosDto>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        g.MapPost("/funciones", async (
                CrearFuncion comando, IManejador<CrearFuncion, MatrizDePermisosDto> manejador, CancellationToken ct) =>
            (await manejador.ManejarAsync(comando, ct)).AHttp(TypedResults.Ok))
            .WithName("CrearFuncion")
            .WithSummary("Agrega una función propia de la empresa.")
            .WithDescription(
                "Con plantilla (Ventas o Administracion) empieza con sus permisos; con null, sin ninguno. El nombre no se "
                + "repite en la empresa, sin importar mayúsculas ni acentos (409). Queda en la bitácora. Regresa la matriz "
                + "resultante.")
            .Produces<MatrizDePermisosDto>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status409Conflict);

        g.MapPut("/funciones/{id:guid}", async (
                Guid id,
                NombreDeFuncion cuerpo,
                IManejador<RenombrarFuncion, MatrizDePermisosDto> manejador,
                CancellationToken ct) =>
            (await manejador.ManejarAsync(new RenombrarFuncion(id, cuerpo.Nombre), ct)).AHttp(TypedResults.Ok))
            .WithName("RenombrarFuncion")
            .WithSummary("Cambia el nombre de una función; quienes la tienen la conservan.")
            .WithDescription(
                "Dirección no se renombra (422). Si cambia, queda en la bitácora. Regresa la matriz resultante.")
            .Produces<MatrizDePermisosDto>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        g.MapDelete("/funciones/{id:guid}", async (
                Guid id, IManejador<EliminarFuncion, MatrizDePermisosDto> manejador, CancellationToken ct) =>
            (await manejador.ManejarAsync(new EliminarFuncion(id), ct)).AHttp(TypedResults.Ok))
            .WithName("EliminarFuncion")
            .WithSummary("Elimina una función que nadie tiene.")
            .WithDescription(
                "Responde 422 si es Dirección o si alguien la tiene, aunque esté desactivado. Queda en la bitácora con los "
                + "permisos que tenía. Regresa la matriz resultante.")
            .Produces<MatrizDePermisosDto>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
    }
}
