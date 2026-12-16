using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;
using Zurqen.Compartido.Endpoints;

namespace Zurqen.Nucleo.Infraestructura.Autenticacion;

/// <summary>
/// Arma las políticas <c>Permiso:&lt;nombre&gt;</c> de <see cref="AutorizacionPorPermiso.RequerirPermiso"/>: los
/// requisitos de la política predeterminada (sesión, sin contraseña temporal, segundo factor) más el permiso. Las demás
/// políticas se resuelven como siempre.
/// </summary>
public sealed class ProveedorDePoliticas(IOptions<AuthorizationOptions> opciones)
    : DefaultAuthorizationPolicyProvider(opciones)
{
    public override async Task<AuthorizationPolicy?> GetPolicyAsync(string policyName)
    {
        if (!policyName.StartsWith(AutorizacionPorPermiso.PrefijoDePolitica, StringComparison.Ordinal))
        {
            return await base.GetPolicyAsync(policyName);
        }

        var permiso = policyName[AutorizacionPorPermiso.PrefijoDePolitica.Length..];
        return new AuthorizationPolicyBuilder(await GetDefaultPolicyAsync())
            .AddRequirements(new RequisitoDePermiso(permiso))
            .Build();
    }
}
