using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Infraestructura;
using Zurqen.Nucleo.Aplicacion.Funciones;
using Zurqen.Nucleo.Aplicacion.Usuarios;
using Zurqen.Nucleo.Dominio.Usuarios;

namespace Zurqen.Nucleo.Infraestructura.Autenticacion;

/// <summary>
/// RF-NUC-02 (S1, D6): quien debe tener segundo factor y no lo ha activado solo puede activarlo; el resto de la API
/// responde 403 con el motivo. Se revisa en cada petición (no viaja en la cookie), así que si la empresa lo vuelve
/// obligatorio para una función, aplica en el siguiente clic.
/// </summary>
public sealed class RequisitoDeSegundoFactor : IAuthorizationRequirement;

public sealed class ManejadorDelSegundoFactor(
    IUsuarioActual usuarioActual,
    IEmpresaActual empresaActual,
    IUsuariosRepositorio usuarios,
    IMembresiasRepositorio membresias,
    IFuncionesRepositorio funciones)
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
            || usuarioActual.UsuarioId is not { } usuarioId
            || empresaActual.EmpresaId is not { } empresaId)
        {
            return;
        }

        var usuario = await usuarios.ObtenerAsync(usuarioId, CancellationToken.None);
        var membresia = await membresias.ObtenerAsync(empresaId, usuarioId, CancellationToken.None);
        if (usuario is null || membresia is null)
        {
            return;
        }

        if (ReglaDeSegundoFactor.DebeActivar(usuario, await funciones.DeAsync(membresia, CancellationToken.None)))
        {
            context.Fail(new AuthorizationFailureReason(this, MensajesDeSegundoFactor.Obligatorio));
            return;
        }

        context.Succeed(requirement);
    }
}
