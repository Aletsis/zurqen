using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Zurqen.Compartido.Composicion;

/// <summary>
/// Módulo de negocio que un host compone: registra sus servicios y publica sus rutas
/// bajo <c>/api/v1/{Ruta}</c>. Los hosts solo conocen esta interfaz.
/// </summary>
public interface IModulo
{
    /// <summary>Segmento de URL del módulo, en minúsculas (por ejemplo <c>nucleo</c>).</summary>
    string Ruta { get; }

    void RegistrarServicios(IServiceCollection servicios, IConfiguration configuracion);

    void MapearEndpoints(IEndpointRouteBuilder rutas);
}
