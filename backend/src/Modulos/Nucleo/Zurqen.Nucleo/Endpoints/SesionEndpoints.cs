using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Endpoints;
using Zurqen.Nucleo.Aplicacion.Sesion;
using Zurqen.Nucleo.Infraestructura.Autenticacion;

namespace Zurqen.Nucleo.Endpoints;

/// <summary>RF-NUC-01 y RNF-SEG-04: iniciar y cerrar sesión, consultar la sesión y cambiar la contraseña.</summary>
internal static class SesionEndpoints
{
    public static void MapearSesion(this IEndpointRouteBuilder rutas)
    {
        var g = rutas.MapGroup("/sesion").WithTags("Sesión");

        g.MapPost("/", async (
                IniciarSesion comando,
                IManejador<IniciarSesion, SesionIniciada> manejador,
                CancellationToken ct) =>
            (await manejador.ManejarAsync(comando, ct)).AHttp(_ => TypedResults.NoContent()))
            .AllowAnonymous()
            .RequireRateLimiting(RegistroDeAutenticacion.LimiteDeCredenciales)
            .WithName("IniciarSesion")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status423Locked)
            .ProducesProblem(StatusCodes.Status429TooManyRequests);

        g.MapGet("/", async (IManejador<ObtenerSesion, SesionDto> manejador, CancellationToken ct) =>
            (await manejador.ManejarAsync(new ObtenerSesion(), ct)).AHttp(TypedResults.Ok))
            .RequireAuthorization(RegistroDeAutenticacion.PoliticaDeSesion)
            .WithName("ObtenerSesion")
            .Produces<SesionDto>()
            .ProducesProblem(StatusCodes.Status401Unauthorized);

        // Sin exigir sesión: salir con una cookie vencida no es un error.
        g.MapDelete("/", async (IManejador<CerrarSesion, SinContenido> manejador, CancellationToken ct) =>
            (await manejador.ManejarAsync(new CerrarSesion(), ct)).AHttp(_ => TypedResults.NoContent()))
            .AllowAnonymous()
            .WithName("CerrarSesion")
            .Produces(StatusCodes.Status204NoContent);

        g.MapPut("/contrasena", async (
                CambiarContrasena comando,
                IManejador<CambiarContrasena, SinContenido> manejador,
                CancellationToken ct) =>
            (await manejador.ManejarAsync(comando, ct)).AHttp(_ => TypedResults.NoContent()))
            .RequireAuthorization(RegistroDeAutenticacion.PoliticaDeSesion)
            .RequireRateLimiting(RegistroDeAutenticacion.LimiteDeCredenciales)
            .WithName("CambiarContrasena")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status429TooManyRequests);
    }
}
