using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Composicion;
using Zurqen.Compartido.Infraestructura;
using Zurqen.Facturacion.Aplicacion.Archivos;
using Zurqen.Facturacion.Aplicacion.Cfdi;
using Zurqen.Facturacion.Aplicacion.Facturas;
using Zurqen.Facturacion.Aplicacion.Pac;
using Zurqen.Facturacion.Aplicacion.Textos;
using Zurqen.Facturacion.Aplicacion.Timbrado;
using Zurqen.Facturacion.Dominio.Permisos;
using Zurqen.Facturacion.Endpoints;
using Zurqen.Facturacion.Infraestructura.Archivos;
using Zurqen.Facturacion.Infraestructura.Cfdi;
using Zurqen.Facturacion.Infraestructura.Datos;
using Zurqen.Facturacion.Infraestructura.Facturas;
using Zurqen.Facturacion.Infraestructura.Pac;
using Zurqen.Facturacion.Infraestructura.Pac.Facturama;
using Zurqen.Facturacion.Infraestructura.Pac.SwSapien;
using Zurqen.Facturacion.Infraestructura.Textos;
using Zurqen.Facturacion.Infraestructura.Timbrado;
using Zurqen.Nucleo.Contratos.Modulos;
using Zurqen.Nucleo.Contratos.Tareas;

namespace Zurqen.Facturacion;

/// <summary>Facturación: los CFDI de la empresa. Es el único módulo que los crea; los que venden le mandan sus ventas.</summary>
public sealed class ModuloFacturacion : IModulo
{
    private const string Clave = "facturacion";

    public ManifiestoDeModulo Manifiesto { get; } = new(
        Clave,
        "Facturación",
        "Facturas CFDI 4.0 a los clientes y con los productos de Comercial, con los impuestos ya calculados.",
        EsBase: false,
        Dependencias: ["comercial"],
        Permisos: DeclaracionesDeFacturacion.Todas);

    public void RegistrarServicios(IServiceCollection servicios, IConfiguration configuracion)
    {
        servicios.AgregarContexto<FacturacionDbContext>(configuracion, FacturacionDbContext.Esquema);

        // RF-FAC-01.
        servicios.TryAddSingleton(TimeProvider.System);
        servicios.AddScoped<IFacturasRepositorio, FacturasRepositorioEf>();
        servicios.AddScoped<PreparacionDePartidas>();
        servicios.AddScoped<PreparacionDeFactura>();
        servicios.AddScoped<PreparacionDeFacturaGlobal>();
        servicios.AddScoped<GuardadoDeFactura>();
        servicios.AddSingleton<ILectorDeHojas, LectorDeHojas>();
        servicios.AddScoped<IManejador<LeerVentasDeArchivo, VentasDeArchivoDto>, LeerVentasDeArchivoManejador>();
        servicios.AddScoped<IManejador<CalcularFacturaGlobal, TotalesDto>, CalcularFacturaGlobalManejador>();
        servicios.AddScoped<IManejador<CrearFacturaGlobal, FacturaDto>, CrearFacturaGlobalManejador>();
        servicios.AddScoped<IManejador<EditarFacturaGlobal, FacturaDto>, EditarFacturaGlobalManejador>();
        servicios.AddScoped<PresentacionDeFactura>();
        servicios.AddScoped<IManejador<ListarFacturas, Pagina<FacturaDeListaDto>>, ListarFacturasManejador>();
        servicios.AddScoped<IManejador<ObtenerFactura, FacturaDto>, ObtenerFacturaManejador>();
        servicios.AddScoped<
            IManejador<ObtenerOpcionesDeFactura, IReadOnlyList<SucursalParaFacturarDto>>, ObtenerOpcionesDeFacturaManejador>();
        servicios.AddScoped<IManejador<CalcularFactura, FacturaCalculadaDto>, CalcularFacturaManejador>();
        servicios.AddScoped<IManejador<CrearFactura, FacturaDto>, CrearFacturaManejador>();
        servicios.AddScoped<IManejador<EditarFactura, FacturaDto>, EditarFacturaManejador>();
        servicios.AddScoped<IManejador<EliminarFactura, SinContenido>, EliminarFacturaManejador>();

        // RF-FAC-02: los archivos del SAT se leen una sola vez.
        servicios.AddSingleton<IReglasDelXml, ReglasDelXmlDelSat>();
        servicios.AddScoped<IManejador<EmitirFactura, FacturaDto>, EmitirFacturaManejador>();

        // RF-FAC-06. IAlmacenArchivos lo registra el host.
        servicios.AddSingleton<IPdfDeFactura, PdfDeFactura>();
        servicios.AddScoped<ArchivosDeFactura>();
        servicios.AddScoped<IManejador<DescargarXml, ArchivoDeFactura>, DescargarXmlManejador>();
        servicios.AddScoped<IManejador<DescargarPdf, ArchivoDeFactura>, DescargarPdfManejador>();

        // RF-FAC-10. ICifradorDeSecretos lo registra el host. Un PAC más es otro IProveedorTimbrado.
        servicios.AddSingleton<IProveedorTimbrado, PacSimulado>();
        servicios.AgregarFacturama();
        servicios.AgregarSwSapien();
        servicios.AddSingleton<IProveedoresDePac, ProveedoresDePac>();
        servicios.AddScoped<ICuentasDePacRepositorio, CuentasDePacRepositorioEf>();
        servicios.AddScoped<CredencialesDelPac>();
        servicios.AddScoped<IManejador<ObtenerPac, PacDto>, ObtenerPacManejador>();
        servicios.AddScoped<IManejador<GuardarPac, CuentaDePacDto>, GuardarPacManejador>();
        servicios.AddScoped<IManejador<ProbarPac, PruebaDePacDto>, ProbarPacManejador>();

        // RF-FAC-13.
        servicios.AddScoped<ITextosDelPdfRepositorio, TextosDelPdfRepositorioEf>();
        servicios.AddScoped<IManejador<ObtenerTextosDelPdf, TextosDelPdfDto>, ObtenerTextosDelPdfManejador>();
        servicios.AddScoped<IManejador<GuardarTextosDelPdf, TextosDelPdfDto>, GuardarTextosDelPdfManejador>();

        // RF-FAC-03 y RF-FAC-04: solo el Worker la ejecuta.
        servicios.AddScoped<ITimbradoRepositorio, TimbradoRepositorioEf>();
        servicios.AddScoped<IManejador<ReintentarTimbrado, FacturaDto>, ReintentarTimbradoManejador>();
        servicios.AddScoped<IManejador<DescartarFactura, FacturaDto>, DescartarFacturaManejador>();
        servicios.AddScoped<IAvisosDeTimbradoRepositorio, AvisosDeTimbradoRepositorioEf>();
        servicios.AddScoped<IManejador<ObtenerAvisosDeTimbrado, AvisosDeTimbradoDto>, ObtenerAvisosDeTimbradoManejador>();
        servicios.AddScoped<IRevisionAlDesactivar, FacturasPorTimbrarAlDesactivar>();
        servicios.AgregarTareaPorEmpresa<TimbrarPendientes>(Clave, TimeSpan.FromSeconds(5));
    }

    public void MapearEndpoints(IEndpointRouteBuilder rutas)
    {
        rutas.MapearFacturas();
        rutas.MapearPac();
        rutas.MapearFacturasGlobales();
        rutas.MapearTextosDelPdf();
    }
}
