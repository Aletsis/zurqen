using Microsoft.AspNetCore.Authorization;
using Zurqen.Compartido.Endpoints;
using Zurqen.Nucleo.Aplicacion.Modulos;
using Zurqen.Nucleo.Contratos.Modulos;

namespace Zurqen.Nucleo.Infraestructura.Autenticacion;

/// <summary>
/// RF-NUC-13: concede <see cref="RequisitoDeModuloActivo"/> si el módulo está activo en la empresa activa. Si no, el 403
/// lo explica con el nombre del módulo.
/// </summary>
public sealed class ManejadorDeModuloActivo(IModulosActivos modulosActivos, ReglasDeModulos reglas)
    : AuthorizationHandler<RequisitoDeModuloActivo>
{
    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context, RequisitoDeModuloActivo requirement)
    {
        if ((await modulosActivos.ObtenerAsync(CancellationToken.None)).Contains(requirement.Clave))
        {
            context.Succeed(requirement);
            return;
        }

        var nombre = reglas.Buscar(requirement.Clave)?.Nombre ?? requirement.Clave;
        context.Fail(new AuthorizationFailureReason(this, MensajesDeModulos.Inactivo(nombre)));
    }
}
