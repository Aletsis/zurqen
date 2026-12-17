using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Zurqen.Compartido.Endpoints;

namespace Zurqen.Compartido.Composicion;

/// <summary>Los manifiestos de los módulos que compone el host, en el orden en que se registraron.</summary>
public sealed record ModulosCompuestos(IReadOnlyList<ManifiestoDeModulo> Manifiestos);

public static class ComposicionDeModulos
{
    /// <summary>
    /// Registra los servicios de cada módulo y sus manifiestos (<see cref="ModulosCompuestos"/>). Los dos hosts componen
    /// así los mismos módulos. No arranca si dos módulos usan la misma clave, si un permiso se declara dos veces o si uno
    /// depende de un módulo que el host no compone.
    /// </summary>
    public static IServiceCollection AgregarModulos(
        this IServiceCollection servicios, IConfiguration configuracion, IReadOnlyList<IModulo> modulos)
    {
        var manifiestos = modulos.Select(m => m.Manifiesto).ToList();
        if (ProblemaConLosManifiestos(manifiestos) is { } problema)
        {
            throw new InvalidOperationException(problema);
        }

        foreach (var modulo in modulos)
        {
            modulo.RegistrarServicios(servicios, configuracion);
        }

        servicios.AddSingleton(new ModulosCompuestos(manifiestos));
        return servicios;
    }

    /// <summary>
    /// Publica las rutas de cada módulo bajo <c>/&lt;clave&gt;</c> de <paramref name="v1"/>. Las de un módulo que no es base
    /// exigen además que esté activo en la empresa (RF-NUC-13): una empresa sin el módulo recibe 403.
    /// </summary>
    public static IEndpointRouteBuilder MapearModulos(this IEndpointRouteBuilder v1, IEnumerable<IModulo> modulos)
    {
        foreach (var modulo in modulos)
        {
            var grupo = v1.MapGroup($"/{modulo.Manifiesto.Clave}");
            if (!modulo.Manifiesto.EsBase)
            {
                grupo.RequerirModuloActivo(modulo.Manifiesto.Clave);
            }

            modulo.MapearEndpoints(grupo);
        }

        return v1;
    }

    /// <summary>
    /// null si las claves y los nombres de permiso son únicos, y cada dependencia es un módulo compuesto que no es base.
    /// </summary>
    public static string? ProblemaConLosManifiestos(IReadOnlyList<ManifiestoDeModulo> manifiestos)
    {
        if (manifiestos.GroupBy(m => m.Clave).FirstOrDefault(g => g.Count() > 1) is { } repetida)
        {
            return $"Dos módulos usan la clave {repetida.Key}.";
        }

        if (manifiestos.SelectMany(m => m.Permisos).GroupBy(d => d.Permiso).FirstOrDefault(g => g.Count() > 1)
            is { } permiso)
        {
            return $"El permiso {permiso.Key} está declarado más de una vez; los nombres de permiso son únicos en la "
                + "plataforma.";
        }

        var porClave = manifiestos.ToDictionary(m => m.Clave);
        foreach (var manifiesto in manifiestos)
        {
            foreach (var dependencia in manifiesto.Dependencias)
            {
                if (!porClave.TryGetValue(dependencia, out var destino))
                {
                    return $"El módulo {manifiesto.Clave} depende de {dependencia}, que el host no compone.";
                }

                if (destino.EsBase || dependencia == manifiesto.Clave)
                {
                    return $"El módulo {manifiesto.Clave} no puede depender de {dependencia}: los módulos base siempre "
                        + "están activos y un módulo no depende de sí mismo.";
                }
            }
        }

        return null;
    }
}
