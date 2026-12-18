using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Zurqen.Compartido.Composicion;

/// <summary>
/// Módulo de negocio que un host compone: publica su manifiesto, registra sus servicios y publica sus rutas bajo
/// <c>/api/v1/{Manifiesto.Clave}</c>. Los hosts solo conocen esta interfaz.
/// </summary>
public interface IModulo
{
    ManifiestoDeModulo Manifiesto { get; }

    void RegistrarServicios(IServiceCollection servicios, IConfiguration configuracion);

    void MapearEndpoints(IEndpointRouteBuilder rutas);
}
