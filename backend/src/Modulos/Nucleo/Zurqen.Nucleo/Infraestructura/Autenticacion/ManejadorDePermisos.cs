using Microsoft.AspNetCore.Authorization;
using Zurqen.Compartido.Endpoints;
using Zurqen.Nucleo.Aplicacion.Permisos;
using Zurqen.Nucleo.Dominio.Permisos;
using Zurqen.Compartido.Dominio;

namespace Zurqen.Nucleo.Infraestructura.Autenticacion;

/// <summary>
/// RF-NUC-03 (S1, D5): concede <see cref="RequisitoDePermiso"/> si alguna función de la persona tiene alguno de sus
/// permisos en la matriz efectiva de la empresa activa. Un permiso que no existe o que no está disponible en la empresa
/// (de un módulo inactivo) no concede nada.
/// </summary>
public sealed class ManejadorDePermisos(IAccesoActual accesoActual, CatalogoDePermisos catalogo)
    : AuthorizationHandler<RequisitoDePermiso>
{
    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context, RequisitoDePermiso requirement)
    {
        // Un nombre que ningún módulo publica no concede nada: ni siquiera se lee el acceso.
        var existentes = catalogo.Todos.Select(d => d.Permiso).ToHashSet();
        var pedidos = requirement.Permisos.Select(nombre => new Permiso(nombre)).Where(existentes.Contains).ToList();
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
