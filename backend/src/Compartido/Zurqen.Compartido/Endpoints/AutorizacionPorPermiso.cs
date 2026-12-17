using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;

namespace Zurqen.Compartido.Endpoints;

/// <summary>
/// Requisito de uno o varios permisos por nombre (RF-NUC-03; S1, D5): basta con tener uno de
/// <paramref name="Permisos"/>. Lo evalúa el Núcleo en cada petición con la matriz efectiva de la empresa activa;
/// Compartido no conoce los permisos porque no referencia módulos.
/// </summary>
public sealed record RequisitoDePermiso(IReadOnlyList<string> Permisos) : IAuthorizationRequirement
{
    public RequisitoDePermiso(string permiso)
        : this([permiso])
    {
    }

    /// <summary>Dos requisitos son iguales si piden los mismos permisos en el mismo orden.</summary>
    public bool Equals(RequisitoDePermiso? otro) => otro is not null && Permisos.SequenceEqual(otro.Permisos);

    public override int GetHashCode() => string.Join(AutorizacionPorPermiso.SeparadorDePermisos, Permisos).GetHashCode();
}

public static class AutorizacionPorPermiso
{
    /// <summary>Prefijo de las políticas por permiso, por ejemplo <c>Permiso:VerBitacora</c>.</summary>
    public const string PrefijoDePolitica = "Permiso:";

    /// <summary>
    /// Separa los permisos de <see cref="RequerirAlgunPermiso"/>, por ejemplo
    /// <c>Permiso:AdministrarUsuarios|EditarDatosDePersonas</c>.
    /// </summary>
    public const char SeparadorDePermisos = '|';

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

    /// <summary>
    /// Como <see cref="RequerirPermiso"/>, pero basta con uno de <paramref name="permisos"/>; por ejemplo, la lista de
    /// personas la lee quien las administra y quien edita sus datos.
    /// </summary>
    public static TBuilder RequerirAlgunPermiso<TBuilder, TPermiso>(this TBuilder endpoint, params TPermiso[] permisos)
        where TBuilder : IEndpointConventionBuilder
        where TPermiso : struct, Enum
    {
        if (permisos.Length < 2)
        {
            throw new ArgumentException("Con un solo permiso, usa RequerirPermiso.", nameof(permisos));
        }

        return endpoint.RequireAuthorization(PrefijoDePolitica + string.Join(SeparadorDePermisos, permisos));
    }

    /// <summary>Los permisos de una política <c>Permiso:…</c>; null si la política no es de permisos.</summary>
    public static IReadOnlyList<string>? PermisosDe(string politica) =>
        politica.StartsWith(PrefijoDePolitica, StringComparison.Ordinal)
            ? politica[PrefijoDePolitica.Length..].Split(SeparadorDePermisos)
            : null;
}
