using Microsoft.AspNetCore.Authorization;
using Zurqen.Compartido.Endpoints;
using Zurqen.Nucleo.Aplicacion.Permisos;
using Zurqen.Nucleo.Contratos.Permisos;

namespace Zurqen.Nucleo.Infraestructura.Autenticacion;

/// <summary>
/// RF-NUC-03 (S1, D5): concede <see cref="RequisitoDePermiso"/> si alguna función de la persona tiene alguno de sus
/// permisos en la matriz efectiva de la empresa activa. Un permiso que no existe no concede nada.
/// </summary>
public sealed class ManejadorDePermisos(IAccesoActual accesoActual) : AuthorizationHandler<RequisitoDePermiso>
{
    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context, RequisitoDePermiso requirement)
    {
        var pedidos = requirement.Permisos
            .Select(nombre => Enum.TryParse<Permiso>(nombre, out var permiso) && permiso.ToString() == nombre
                ? permiso
                : (Permiso?)null)
            .OfType<Permiso>()
            .ToList();
        if (pedidos.Count > 0
            && await accesoActual.ObtenerAsync(CancellationToken.None) is { } acceso
            && pedidos.Exists(acceso.Puede))
        {
            context.Succeed(requirement);
            return;
        }

        context.Fail(new AuthorizationFailureReason(this, RespuestasDeAutorizacion.SinPermiso));
    }
}
