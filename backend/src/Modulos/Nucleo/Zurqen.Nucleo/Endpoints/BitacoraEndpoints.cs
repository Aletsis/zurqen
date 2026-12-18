using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Endpoints;
using Zurqen.Nucleo.Aplicacion.Bitacora;
using Zurqen.Nucleo.Contratos.Permisos;

namespace Zurqen.Nucleo.Endpoints;

/// <summary>RF-NUC-05: consulta de la bitácora de la empresa activa. Solo lectura: no hay ruta para cambiarla.</summary>
internal static class BitacoraEndpoints
{
    public static void MapearBitacora(this IEndpointRouteBuilder rutas)
    {
        var g = rutas.MapGroup("/bitacora").WithTags("Bitácora");

        g.MapGet("/", async (
                Guid? usuario,
                string? accion,
                DateTimeOffset? desde,
                DateTimeOffset? hasta,
                string? cursor,
                int? limite,
                IManejador<ListarBitacora, Pagina<RegistroDeBitacoraDto>> manejador,
                CancellationToken ct) =>
            (await manejador.ManejarAsync(new ListarBitacora(usuario, accion, desde, hasta, cursor, limite), ct))
                .AHttp(TypedResults.Ok))
            .WithName("ListarBitacora")
            .WithSummary("Bitácora de la empresa activa, del registro más reciente al más antiguo.")
            .WithDescription(
                "Filtros opcionales: usuario (id; lo que hizo la persona y lo que se hizo sobre ella), accion (exacta, por ejemplo sesion.iniciada), desde (incluida) y "
                + "hasta (no incluida), en ISO 8601. Requiere el permiso VerBitacora.")
            .RequerirPermiso(PermisoDelNucleo.VerBitacora)
            .Produces<Pagina<RegistroDeBitacoraDto>>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        g.MapGet("/filtros", async (
                IManejador<ObtenerFiltrosDeBitacora, FiltrosDeBitacoraDto> manejador,
                CancellationToken ct) =>
            (await manejador.ManejarAsync(new ObtenerFiltrosDeBitacora(), ct)).AHttp(TypedResults.Ok))
            .WithName("ObtenerFiltrosDeBitacora")
            .WithSummary("Personas de la empresa y acciones registradas, para filtrar la bitácora.")
            .WithDescription("Requiere el permiso VerBitacora; no hace falta AdministrarUsuarios.")
            .RequerirPermiso(PermisoDelNucleo.VerBitacora)
            .Produces<FiltrosDeBitacoraDto>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);
    }
}
