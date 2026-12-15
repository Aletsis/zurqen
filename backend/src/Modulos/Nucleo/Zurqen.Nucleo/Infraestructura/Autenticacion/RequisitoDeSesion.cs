using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;

namespace Zurqen.Nucleo.Infraestructura.Autenticacion;

/// <summary>
/// Requisito de la política de respaldo: todo endpoint que no declara otra cosa exige sesión (S1, D5). Una ruta que
/// no existe no es un endpoint: sigue respondiendo 404 en vez de pedir sesión.
/// </summary>
public sealed class RequisitoDeSesion : AuthorizationHandler<RequisitoDeSesion>, IAuthorizationRequirement
{
    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, RequisitoDeSesion requirement)
    {
        var sinEndpoint = context.Resource is HttpContext http && http.GetEndpoint() is null;
        if (sinEndpoint || context.User.Identity?.IsAuthenticated == true)
        {
            context.Succeed(requirement);
        }

        return Task.CompletedTask;
    }
}
