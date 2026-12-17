using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;

namespace Zurqen.Compartido.Endpoints;

/// <summary>
/// Requisito de que el módulo <paramref name="Clave"/> esté activo en la empresa activa (RF-NUC-13). Lo evalúa el
/// Núcleo en cada petición, así que activar o desactivar aplica en el siguiente clic.
/// </summary>
public sealed record RequisitoDeModuloActivo(string Clave) : IAuthorizationRequirement;

public static class AutorizacionPorModulo
{
    /// <summary>Prefijo de las políticas por módulo, por ejemplo <c>ModuloActivo:comercial</c>.</summary>
    public const string PrefijoDePolitica = "ModuloActivo:";

    /// <summary>
    /// Las rutas exigen la sesión completa y que el módulo esté activo. Los hosts lo agregan al grupo de cada módulo que
    /// no es base (<see cref="Composicion.ComposicionDeModulos.MapearModulos"/>); un módulo no lo declara por su cuenta.
    /// Va como política por nombre por la misma razón que <see cref="AutorizacionPorPermiso.RequerirPermiso"/>.
    /// </summary>
    public static TBuilder RequerirModuloActivo<TBuilder>(this TBuilder endpoint, string clave)
        where TBuilder : IEndpointConventionBuilder =>
        endpoint.RequireAuthorization(PrefijoDePolitica + clave);

    /// <summary>La clave de una política <c>ModuloActivo:…</c>; null si la política no es de módulo.</summary>
    public static string? ClaveDe(string politica) =>
        politica.StartsWith(PrefijoDePolitica, StringComparison.Ordinal) && politica.Length > PrefijoDePolitica.Length
            ? politica[PrefijoDePolitica.Length..]
            : null;
}
