using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Endpoints;
using Zurqen.Nucleo.Aplicacion.SegundoFactor;
using Zurqen.Nucleo.Aplicacion.Sesion;
using Zurqen.Nucleo.Infraestructura.Autenticacion;

namespace Zurqen.Nucleo.Endpoints;

/// <summary>Respuesta de <c>POST /sesion</c>: con segundo factor, la sesión llega al verificar el código.</summary>
public sealed record InicioDeSesionDto(bool RequiereSegundoFactor);

/// <summary>
/// RF-NUC-01, RF-NUC-02 y RNF-SEG-04: iniciar y cerrar sesión, consultar la sesión, cambiar la contraseña y el
/// segundo factor.
/// </summary>
internal static class SesionEndpoints
{
    public static void MapearSesion(this IEndpointRouteBuilder rutas)
    {
        var g = rutas.MapGroup("/sesion").WithTags("Sesión");

        g.MapPost("/", async (
                IniciarSesion comando,
                IManejador<IniciarSesion, SesionIniciada> manejador,
                CancellationToken ct) =>
            (await manejador.ManejarAsync(comando, ct))
                .AHttp(s => TypedResults.Ok(new InicioDeSesionDto(s.RequiereSegundoFactor))))
            .AllowAnonymous()
            .RequireRateLimiting(RegistroDeAutenticacion.LimiteDeCredenciales)
            .WithName("IniciarSesion")
            .Produces<InicioDeSesionDto>()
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

        g.MapearSegundoFactor();
    }

    private static void MapearSegundoFactor(this RouteGroupBuilder sesion)
    {
        var g = sesion.MapGroup("/segundo-factor");

        // Una clave nueva en cada llamada: la URI se entrega una sola vez.
        g.MapPost("/activacion", async (
                IManejador<IniciarActivacion, ActivacionIniciada> manejador,
                CancellationToken ct) =>
            (await manejador.ManejarAsync(new IniciarActivacion(), ct)).AHttp(TypedResults.Ok))
            .RequireAuthorization(RegistroDeAutenticacion.PoliticaDeActivacion)
            .WithName("IniciarActivacionDelSegundoFactor")
            .Produces<ActivacionIniciada>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status409Conflict);

        g.MapPost("/activacion/confirmar", async (
                ConfirmarActivacion comando,
                IManejador<ConfirmarActivacion, ActivacionConfirmada> manejador,
                CancellationToken ct) =>
            (await manejador.ManejarAsync(comando, ct)).AHttp(TypedResults.Ok))
            .RequireAuthorization(RegistroDeAutenticacion.PoliticaDeActivacion)
            .RequireRateLimiting(RegistroDeAutenticacion.LimiteDeCredenciales)
            .WithName("ConfirmarActivacionDelSegundoFactor")
            .Produces<ActivacionConfirmada>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity)
            .ProducesProblem(StatusCodes.Status429TooManyRequests);

        // Sin sesión todavía: la persona llega con la cookie del inicio pendiente que dejó POST /sesion.
        g.MapPost("/verificacion", async (
                VerificarSegundoFactor comando,
                IManejador<VerificarSegundoFactor, SinContenido> manejador,
                CancellationToken ct) =>
            (await manejador.ManejarAsync(comando, ct)).AHttp(_ => TypedResults.NoContent()))
            .AllowAnonymous()
            .RequireRateLimiting(RegistroDeAutenticacion.LimiteDeCredenciales)
            .WithName("VerificarSegundoFactor")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status423Locked)
            .ProducesProblem(StatusCodes.Status429TooManyRequests);

        g.MapPost("/recuperacion", async (
                UsarCodigoDeRecuperacion comando,
                IManejador<UsarCodigoDeRecuperacion, SinContenido> manejador,
                CancellationToken ct) =>
            (await manejador.ManejarAsync(comando, ct)).AHttp(_ => TypedResults.NoContent()))
            .AllowAnonymous()
            .RequireRateLimiting(RegistroDeAutenticacion.LimiteDeCredenciales)
            .WithName("UsarCodigoDeRecuperacion")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status423Locked)
            .ProducesProblem(StatusCodes.Status429TooManyRequests);
    }
}
