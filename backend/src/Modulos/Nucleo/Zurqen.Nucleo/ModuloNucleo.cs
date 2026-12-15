using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Composicion;
using Zurqen.Compartido.Infraestructura;
using Zurqen.Nucleo.Aplicacion.Series;
using Zurqen.Nucleo.Endpoints;
using Zurqen.Nucleo.Infraestructura.Datos;
using Zurqen.Nucleo.Infraestructura.Series;

namespace Zurqen.Nucleo;

/// <summary>Núcleo: empresas, series y multiempresa.</summary>
public sealed class ModuloNucleo : IModulo
{
    public string Ruta => "nucleo";

    public void RegistrarServicios(IServiceCollection servicios, IConfiguration configuracion)
    {
        servicios.AgregarMultiempresa();
        // La cadena se lee al crear el contexto: así el documento OpenAPI se genera en el build sin base de datos.
        servicios.AddDbContext<NucleoDbContext>((sp, options) => options.UsarZurqen(
            configuracion.GetConnectionString("Zurqen")
                ?? throw new InvalidOperationException(
                    "Falta ConnectionStrings:Zurqen. En desarrollo, defínela con dotnet user-secrets (ver README)."),
            sp.GetRequiredService<IEmpresaActual>(),
            NucleoDbContext.Esquema));
        servicios.AddScoped<IUnidadDeTrabajo, UnidadDeTrabajoEf>();

        servicios.AddScoped<ISeriesRepositorio, SeriesRepositorioEf>();
        servicios.AddScoped<IManejador<CrearSerie, SerieDto>, CrearSerieManejador>();
        servicios.AddScoped<IManejador<ListarSeries, Pagina<SerieDto>>, ListarSeriesManejador>();
        servicios.AddScoped<IManejador<ObtenerSerie, SerieDto>, ObtenerSerieManejador>();
    }

    public void MapearEndpoints(IEndpointRouteBuilder rutas) => rutas.MapearSeries();
}
