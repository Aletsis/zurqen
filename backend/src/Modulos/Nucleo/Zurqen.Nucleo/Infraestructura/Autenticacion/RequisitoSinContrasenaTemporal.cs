using Microsoft.AspNetCore.Authorization;
using Zurqen.Compartido.Infraestructura;
using Zurqen.Nucleo.Aplicacion.Sesion;

namespace Zurqen.Nucleo.Infraestructura.Autenticacion;

/// <summary>
/// Quien entra con una contraseña temporal solo puede consultar su sesión, cambiar la contraseña o salir: el resto de
/// la API responde 403 con el motivo.
/// </summary>
public sealed class RequisitoSinContrasenaTemporal
    : AuthorizationHandler<RequisitoSinContrasenaTemporal>, IAuthorizationRequirement
{
    protected override Task HandleRequirementAsync(
        AuthorizationHandlerContext context, RequisitoSinContrasenaTemporal requirement)
    {
        if (context.User.HasClaim(ClaimsDeSesion.DebeCambiarContrasena, bool.TrueString.ToLowerInvariant()))
        {
            context.Fail(new AuthorizationFailureReason(this, MensajesDeSesion.ContrasenaTemporal));
        }
        else
        {
            context.Succeed(requirement);
        }

        return Task.CompletedTask;
    }
}
