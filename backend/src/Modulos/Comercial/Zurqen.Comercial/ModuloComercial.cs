using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Zurqen.Comercial.Aplicacion.Clientes;
using Zurqen.Comercial.Aplicacion.Productos;
using Zurqen.Comercial.Contratos.Clientes;
using Zurqen.Comercial.Contratos.Productos;
using Zurqen.Comercial.Dominio.Permisos;
using Zurqen.Comercial.Endpoints;
using Zurqen.Comercial.Infraestructura.Clientes;
using Zurqen.Comercial.Infraestructura.Datos;
using Zurqen.Comercial.Infraestructura.Productos;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Composicion;
using Zurqen.Compartido.Infraestructura;

namespace Zurqen.Comercial;

/// <summary>Comercial: a quién se le vende y qué. Clientes y productos desde el S2; después, cotizaciones.</summary>
public sealed class ModuloComercial : IModulo
{
    public ManifiestoDeModulo Manifiesto { get; } = new(
        "comercial",
        "Comercial",
        "Clientes con sus datos fiscales y direcciones, y productos y servicios con sus claves del SAT, listos para cotizar y facturar.",
        EsBase: false,
        Dependencias: [],
        Permisos: DeclaracionesComerciales.Todas);

    public void RegistrarServicios(IServiceCollection servicios, IConfiguration configuracion)
    {
        servicios.AgregarContexto<ComercialDbContext>(configuracion, ComercialDbContext.Esquema);
        servicios.TryAddSingleton(TimeProvider.System);

        // RF-COM-01 y RF-COM-02.
        servicios.AddScoped<IClientesRepositorio, ClientesRepositorioEf>();
        servicios.AddScoped<IConsultaClientes, ConsultaClientes>();
        servicios.AddScoped<IManejador<ListarClientes, Pagina<ClienteDto>>, ListarClientesManejador>();
        servicios.AddScoped<IManejador<CrearCliente, ClienteDto>, CrearClienteManejador>();
        servicios.AddScoped<IManejador<EditarCliente, ClienteDto>, EditarClienteManejador>();
        servicios.AddScoped<IManejador<DesactivarCliente, SinContenido>, DesactivarClienteManejador>();

        // RF-COM-07.
        servicios.AddScoped<
            IManejador<ListarDireccionesDeCliente, IReadOnlyList<DireccionDeClienteDto>>,
            ListarDireccionesDeClienteManejador>();
        servicios.AddScoped<
            IManejador<AgregarDireccionDeCliente, DireccionDeClienteDto>, AgregarDireccionDeClienteManejador>();
        servicios.AddScoped<
            IManejador<EditarDireccionDeCliente, DireccionDeClienteDto>, EditarDireccionDeClienteManejador>();
        servicios.AddScoped<
            IManejador<PredeterminarDireccionDeCliente, SinContenido>, PredeterminarDireccionDeClienteManejador>();
        servicios.AddScoped<
            IManejador<DesactivarDireccionDeCliente, SinContenido>, DesactivarDireccionDeClienteManejador>();

        // RF-COM-03.
        servicios.AddScoped<IProductosRepositorio, ProductosRepositorioEf>();
        servicios.AddScoped<IConsultaProductos, ConsultaProductos>();
        servicios.AddScoped<IManejador<ListarProductos, Pagina<ProductoDto>>, ListarProductosManejador>();
        servicios.AddScoped<IManejador<CrearProducto, ProductoDto>, CrearProductoManejador>();
        servicios.AddScoped<IManejador<EditarProducto, ProductoDto>, EditarProductoManejador>();
        servicios.AddScoped<IManejador<CambiarPrecio, ProductoDto>, CambiarPrecioManejador>();
        servicios.AddScoped<IManejador<DesactivarProducto, SinContenido>, DesactivarProductoManejador>();
    }

    public void MapearEndpoints(IEndpointRouteBuilder rutas)
    {
        rutas.MapearClientes();
        rutas.MapearProductos();
    }
}
