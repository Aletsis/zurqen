using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;

namespace Zurqen.Compartido.Endpoints;

/// <summary>
/// Requisito de un permiso por nombre (RF-NUC-03; S1, D5). Lo evalúa el Núcleo en cada petición con la matriz efectiva
/// de la empresa activa; Compartido no conoce los permisos porque no referencia módulos.
/// </summary>
public sealed record RequisitoDePermiso(string Permiso) : IAuthorizationRequirement;

public static class AutorizacionPorPermiso
{
    /// <summary>Prefijo de las políticas por permiso, por ejemplo <c>Permiso:VerBitacora</c>.</summary>
    public const string PrefijoDePolitica = "Permiso:";

    /// <summary>
    /// El endpoint exige la sesión completa y además <paramref name="permiso"/>. Úsalo con el enum <c>Permiso</c> de
    /// <c>Zurqen.Nucleo.Contratos</c>.
    /// </summary>
    /// <remarks>
    /// Va como política por nombre y no como un objeto <see cref="AuthorizationPolicy"/>: al combinar un objeto con
    /// <c>RequireAuthorization()</c>, ASP.NET Core descarta la política predeterminada, y con ella la contraseña temporal
    /// y el segundo factor. El proveedor de políticas del Núcleo arma la política sobre la predeterminada.
    /// </remarks>
    public static TBuilder RequerirPermiso<TBuilder, TPermiso>(this TBuilder endpoint, TPermiso permiso)
        where TBuilder : IEndpointConventionBuilder
        where TPermiso : struct, Enum =>
        endpoint.RequireAuthorization(PrefijoDePolitica + permiso);
}
