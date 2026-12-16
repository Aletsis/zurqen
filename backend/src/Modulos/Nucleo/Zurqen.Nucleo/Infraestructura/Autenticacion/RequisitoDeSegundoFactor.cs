using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Zurqen.Compartido.Infraestructura;
using Zurqen.Nucleo.Aplicacion.Permisos;
using Zurqen.Nucleo.Dominio.Usuarios;

namespace Zurqen.Nucleo.Infraestructura.Autenticacion;

/// <summary>
/// RF-NUC-02 (S1, D6): quien debe tener segundo factor y no lo ha activado solo puede activarlo; el resto de la API
/// responde 403 con el motivo. Se revisa en cada petición (no viaja en la cookie), así que si la empresa lo vuelve
/// obligatorio para una función, aplica en el siguiente clic.
/// </summary>
public sealed class RequisitoDeSegundoFactor : IAuthorizationRequirement;

public sealed class ManejadorDelSegundoFactor(IAccesoActual accesoActual)
    : AuthorizationHandler<RequisitoDeSegundoFactor>
{
    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context, RequisitoDeSegundoFactor requirement)
    {
        // Sin endpoint (404) no hay nada que proteger; sin sesión o con contraseña temporal ya responde otro requisito.
        if (context.Resource is HttpContext http && http.GetEndpoint() is null)
        {
            context.Succeed(requirement);
            return;
        }

        if (context.User.HasClaim(ClaimsDeSesion.DebeCambiarContrasena, bool.TrueString.ToLowerInvariant())
            || await accesoActual.ObtenerAsync(CancellationToken.None) is not { } acceso)
        {
            return;
        }

        if (acceso.DebeActivarSegundoFactor)
        {
            context.Fail(new AuthorizationFailureReason(this, MensajesDeSegundoFactor.Obligatorio));
            return;
        }

        context.Succeed(requirement);
    }
}
