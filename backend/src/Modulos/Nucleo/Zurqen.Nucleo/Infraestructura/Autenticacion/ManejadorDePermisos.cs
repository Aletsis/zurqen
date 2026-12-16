using Microsoft.AspNetCore.Authorization;
using Zurqen.Compartido.Endpoints;
using Zurqen.Nucleo.Aplicacion.Permisos;
using Zurqen.Nucleo.Contratos.Permisos;

namespace Zurqen.Nucleo.Infraestructura.Autenticacion;

/// <summary>
/// RF-NUC-03 (S1, D5): concede <see cref="RequisitoDePermiso"/> si alguna función de la persona tiene el permiso en la
/// matriz efectiva de la empresa activa. Un permiso que no existe se niega.
/// </summary>
public sealed class ManejadorDePermisos(IAccesoActual accesoActual) : AuthorizationHandler<RequisitoDePermiso>
{
    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context, RequisitoDePermiso requirement)
    {
        if (Enum.TryParse<Permiso>(requirement.Permiso, out var permiso)
            && permiso.ToString() == requirement.Permiso
            && await accesoActual.ObtenerAsync(CancellationToken.None) is { } acceso
            && acceso.Puede(permiso))
        {
            context.Succeed(requirement);
            return;
        }

        context.Fail(new AuthorizationFailureReason(this, RespuestasDeAutorizacion.SinPermiso));
    }
}
