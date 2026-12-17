using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;
using Zurqen.Compartido.Endpoints;

namespace Zurqen.Nucleo.Infraestructura.Autenticacion;

/// <summary>
/// Arma las políticas <c>Permiso:&lt;nombre&gt;</c> de <see cref="AutorizacionPorPermiso.RequerirPermiso"/> y
/// <c>Permiso:&lt;nombre&gt;|&lt;nombre&gt;</c> de <see cref="AutorizacionPorPermiso.RequerirAlgunPermiso"/>: los
/// requisitos de la política predeterminada (sesión, sin contraseña temporal, segundo factor) más el permiso o alguno
/// de ellos. Igual con <c>ModuloActivo:&lt;clave&gt;</c> de <see cref="AutorizacionPorModulo.RequerirModuloActivo"/>
/// (RF-NUC-13). Las demás políticas se resuelven como siempre.
/// </summary>
public sealed class ProveedorDePoliticas(IOptions<AuthorizationOptions> opciones)
    : DefaultAuthorizationPolicyProvider(opciones)
{
    public override async Task<AuthorizationPolicy?> GetPolicyAsync(string policyName)
    {
        IAuthorizationRequirement? requisito = AutorizacionPorPermiso.PermisosDe(policyName) is { } permisos
            ? new RequisitoDePermiso(permisos)
            : AutorizacionPorModulo.ClaveDe(policyName) is { } clave
                ? new RequisitoDeModuloActivo(clave)
                : null;
        if (requisito is null)
        {
            return await base.GetPolicyAsync(policyName);
        }

        return new AuthorizationPolicyBuilder(await GetDefaultPolicyAsync()).AddRequirements(requisito).Build();
    }
}
