using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;
using Zurqen.Compartido.Endpoints;

namespace Zurqen.Nucleo.Infraestructura.Autenticacion;

/// <summary>
/// Arma las políticas <c>Permiso:&lt;nombre&gt;</c> de <see cref="AutorizacionPorPermiso.RequerirPermiso"/> y
/// <c>Permiso:&lt;nombre&gt;|&lt;nombre&gt;</c> de <see cref="AutorizacionPorPermiso.RequerirAlgunPermiso"/>: los
/// requisitos de la política predeterminada (sesión, sin contraseña temporal, segundo factor) más el permiso o alguno
/// de ellos. Las demás políticas se resuelven como siempre.
/// </summary>
public sealed class ProveedorDePoliticas(IOptions<AuthorizationOptions> opciones)
    : DefaultAuthorizationPolicyProvider(opciones)
{
    public override async Task<AuthorizationPolicy?> GetPolicyAsync(string policyName)
    {
        if (AutorizacionPorPermiso.PermisosDe(policyName) is not { } permisos)
        {
            return await base.GetPolicyAsync(policyName);
        }

        return new AuthorizationPolicyBuilder(await GetDefaultPolicyAsync())
            .AddRequirements(new RequisitoDePermiso(permisos))
            .Build();
    }
}
