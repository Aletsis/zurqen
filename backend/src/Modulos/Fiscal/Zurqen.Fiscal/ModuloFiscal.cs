using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.DependencyInjection;
using Zurqen.Compartido.Aplicacion.CatalogosSat;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Composicion;
using Zurqen.Compartido.Dominio.CatalogosSat;
using Zurqen.Compartido.Infraestructura;
using Zurqen.Fiscal.Aplicacion.Catalogos;
using Zurqen.Fiscal.Aplicacion.Cfdi;
using Zurqen.Fiscal.Contratos.Cfdi;
using Zurqen.Fiscal.Contratos.Impuestos;
using Zurqen.Fiscal.Dominio.Impuestos;
using Zurqen.Fiscal.Dominio.Permisos;
using Zurqen.Fiscal.Endpoints.Consola;
using Zurqen.Fiscal.Endpoints;
using Zurqen.Fiscal.Infraestructura.Catalogos;
using Zurqen.Fiscal.Infraestructura.Datos;

namespace Zurqen.Fiscal;

/// <summary>Fiscal: catálogos del SAT y, desde el S3, el motor de impuestos que comparten cotización y CFDI.</summary>
public sealed class ModuloFiscal : IModulo
{
    public ManifiestoDeModulo Manifiesto { get; } = new(
        "fiscal",
        "Fiscal",
        "Catálogos del SAT y reglas fiscales que comparten los demás módulos.",
        EsBase: true,
        Dependencias: [],
        Permisos: DeclaracionesFiscales.Todas);

    public void RegistrarServicios(IServiceCollection servicios, IConfiguration configuracion)
    {
        servicios.AgregarContexto<FiscalDbContext>(configuracion, FiscalDbContext.Esquema);
        servicios.TryAddSingleton(TimeProvider.System);

        // RF-FIS-01: consulta con el rol de la aplicación, importación con zurqen_catalogos.
        servicios.AddScoped<IConsultaDeCatalogos, ConsultaDeCatalogosEf>();
        servicios.AddScoped<ICatalogosSat, CatalogosSat>();
        servicios.AddScoped<IManejador<ListarClavesSat, Pagina<ClaveSat>>, ListarClavesSatManejador>();
        servicios.AddScoped<IManejador<SugerirClavesSat, IReadOnlyList<ClaveSat>>, SugerirClavesSatManejador>();

        // RF-FIS-02 a 04: el motor de cálculo y las reglas del CFDI, para Comercial y Facturación.
        servicios.AddSingleton<ICalculadoraDeImpuestos, CalculadoraDeImpuestos>();
        servicios.AddScoped<IReglasDelCfdi, ReglasDelCfdi>();
        servicios.AddScoped<IHoraDeExpedicion, HoraDeExpedicion>();

        servicios.AddSingleton(new ConexionDeCatalogos(configuracion.GetConnectionString(ConexionDeCatalogos.Nombre)));
        servicios.AddScoped<IAlmacenDeCatalogos, AlmacenDeCatalogosEf>();
        servicios.AddSingleton<ILibroDeCatalogos, LibroDeExcel>();
        servicios.AddScoped<IManejador<ImportarCatalogos, IReadOnlyList<CatalogoImportado>>, ImportarCatalogosManejador>();
        servicios.AddSingleton<IComandoDeConsola, ImportarCatalogosComando>();
    }

    public void MapearEndpoints(IEndpointRouteBuilder rutas) => rutas.MapearCatalogos();
}
