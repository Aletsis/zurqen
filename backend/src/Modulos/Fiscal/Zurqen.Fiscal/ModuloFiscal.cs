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
        servicios.AgregarMultiempresa();
        // La cadena se lee al crear el contexto: así el documento OpenAPI se genera en el build sin base de datos.
        servicios.AddDbContext<FiscalDbContext>((sp, options) => options.UsarZurqen(
            configuracion.GetConnectionString("Zurqen")
                ?? throw new InvalidOperationException(
                    "Falta ConnectionStrings:Zurqen. En desarrollo, defínela con dotnet user-secrets (ver README)."),
            sp.GetRequiredService<IEmpresaActual>(),
            FiscalDbContext.Esquema,
            sp.GetRequiredService<IUsuarioActual>()));
        servicios.TryAddSingleton(TimeProvider.System);

        // RF-FIS-01: consulta con el rol de la aplicación, importación con zurqen_catalogos.
        servicios.AddScoped<IConsultaDeCatalogos, ConsultaDeCatalogosEf>();
        servicios.AddScoped<ICatalogosSat, CatalogosSat>();
        servicios.AddScoped<IManejador<ListarClavesSat, Pagina<ClaveSat>>, ListarClavesSatManejador>();
        servicios.AddSingleton(new ConexionDeCatalogos(configuracion.GetConnectionString(ConexionDeCatalogos.Nombre)));
        servicios.AddScoped<IAlmacenDeCatalogos, AlmacenDeCatalogosEf>();
        servicios.AddSingleton<ILibroDeCatalogos, LibroDeExcel>();
        servicios.AddScoped<IManejador<ImportarCatalogos, IReadOnlyList<CatalogoImportado>>, ImportarCatalogosManejador>();
        servicios.AddSingleton<IComandoDeConsola, ImportarCatalogosComando>();
    }

    public void MapearEndpoints(IEndpointRouteBuilder rutas) => rutas.MapearCatalogos();
}
