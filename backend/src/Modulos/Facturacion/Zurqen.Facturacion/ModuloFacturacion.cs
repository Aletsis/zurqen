using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Zurqen.Compartido.Composicion;
using Zurqen.Compartido.Infraestructura;
using Zurqen.Facturacion.Aplicacion.Facturas;
using Zurqen.Facturacion.Dominio.Permisos;
using Zurqen.Facturacion.Infraestructura.Datos;
using Zurqen.Facturacion.Infraestructura.Facturas;

namespace Zurqen.Facturacion;

/// <summary>Facturación: los CFDI de la empresa. Es el único módulo que los crea; los que venden le mandan sus ventas.</summary>
public sealed class ModuloFacturacion : IModulo
{
    public ManifiestoDeModulo Manifiesto { get; } = new(
        "facturacion",
        "Facturación",
        "Facturas CFDI 4.0 a los clientes y con los productos de Comercial, con los impuestos ya calculados.",
        EsBase: false,
        Dependencias: ["comercial"],
        Permisos: DeclaracionesDeFacturacion.Todas);

    public void RegistrarServicios(IServiceCollection servicios, IConfiguration configuracion)
    {
        servicios.AgregarContexto<FacturacionDbContext>(configuracion, FacturacionDbContext.Esquema);

        // RF-FAC-01.
        servicios.AddScoped<IFacturasRepositorio, FacturasRepositorioEf>();
    }

    public void MapearEndpoints(IEndpointRouteBuilder rutas)
    {
    }
}
