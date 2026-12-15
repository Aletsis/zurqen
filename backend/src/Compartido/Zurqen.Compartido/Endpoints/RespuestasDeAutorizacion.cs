using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;
using Microsoft.AspNetCore.Http;

namespace Zurqen.Compartido.Endpoints;

/// <summary>
/// Responde con ProblemDetails en español cuando la autorización niega una petición: 401 sin sesión y 403 con el
/// motivo del requisito que falló (por ejemplo, la contraseña temporal sin cambiar). Sin esto, la cookie redirigiría
/// a una página de inicio de sesión que la API no tiene.
/// </summary>
public sealed class RespuestasDeAutorizacion : IAuthorizationMiddlewareResultHandler
{
    public const string SinSesion = "Inicia sesión para continuar.";

    public const string SinPermiso = "No tienes permiso para realizar esta acción.";

    private readonly AuthorizationMiddlewareResultHandler predeterminado = new();

    public Task HandleAsync(
        RequestDelegate next, HttpContext context, AuthorizationPolicy policy, PolicyAuthorizationResult authorizeResult)
    {
        if (authorizeResult.Challenged)
        {
            return TypedResults.Problem(
                title: "Sesión requerida", detail: SinSesion, statusCode: StatusCodes.Status401Unauthorized)
                .ExecuteAsync(context);
        }

        if (authorizeResult.Forbidden)
        {
            var motivo = authorizeResult.AuthorizationFailure?.FailureReasons.FirstOrDefault()?.Message ?? SinPermiso;
            return TypedResults.Problem(
                title: "Acceso denegado", detail: motivo, statusCode: StatusCodes.Status403Forbidden)
                .ExecuteAsync(context);
        }

        return predeterminado.HandleAsync(next, context, policy, authorizeResult);
    }
}
