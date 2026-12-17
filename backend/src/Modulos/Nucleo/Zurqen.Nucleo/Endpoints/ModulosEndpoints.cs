using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Endpoints;
using Zurqen.Nucleo.Aplicacion.Modulos;
using Zurqen.Nucleo.Contratos.Permisos;

namespace Zurqen.Nucleo.Endpoints;

/// <summary>RF-NUC-13: los módulos de la empresa activa (Configuración › Módulos).</summary>
internal static class ModulosEndpoints
{
    public static void MapearModulos(this IEndpointRouteBuilder rutas)
    {
        var g = rutas.MapGroup("/modulos").WithTags("Módulos")
            .RequerirPermiso(PermisoDelNucleo.AdministrarModulos);

        g.MapGet("/", async (
                IManejador<ListarModulos, IReadOnlyList<ModuloDto>> manejador, CancellationToken ct) =>
            (await manejador.ManejarAsync(new ListarModulos(), ct)).AHttp(TypedResults.Ok))
            .WithName("ListarModulos")
            .WithSummary("Módulos de la plataforma y su estado en la empresa activa.")
            .WithDescription(
                "En el orden del menú. Los base siempre están activos. Cada módulo dice de cuáles depende y si el plan "
                + "de la empresa lo incluye. Requiere el permiso AdministrarModulos.")
            .Produces<IReadOnlyList<ModuloDto>>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        g.MapPut("/{clave}", async (
                string clave,
                EstadoDeModulo estado,
                IManejador<CambiarModulo, IReadOnlyList<ModuloDto>> manejador,
                CancellationToken ct) =>
            (await manejador.ManejarAsync(new CambiarModulo(clave, estado.Activo), ct)).AHttp(TypedResults.Ok))
            .WithName("CambiarModulo")
            .WithSummary("Activa o desactiva un módulo en la empresa activa.")
            .WithDescription(
                "Activar exige sus dependencias activas y que el plan lo incluya; desactivar se niega si otro módulo "
                + "activo depende de él o si es base (422). Desactivar no borra datos. Cada cambio queda en la "
                + "bitácora. Regresa todos los módulos con su estado nuevo.")
            .Produces<IReadOnlyList<ModuloDto>>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
    }
}
