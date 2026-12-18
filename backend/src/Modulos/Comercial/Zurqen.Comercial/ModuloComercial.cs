using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Zurqen.Comercial.Dominio.Permisos;
using Zurqen.Compartido.Composicion;

namespace Zurqen.Comercial;

/// <summary>Comercial: a quién se le vende y qué. Clientes desde el S2; después productos y cotizaciones.</summary>
public sealed class ModuloComercial : IModulo
{
    public ManifiestoDeModulo Manifiesto { get; } = new(
        "comercial",
        "Comercial",
        "Clientes con sus datos fiscales, listos para cotizarles y facturarles.",
        EsBase: false,
        Dependencias: [],
        Permisos: DeclaracionesComerciales.Todas);

    public void RegistrarServicios(IServiceCollection servicios, IConfiguration configuracion)
    {
    }

    public void MapearEndpoints(IEndpointRouteBuilder rutas)
    {
    }
}
