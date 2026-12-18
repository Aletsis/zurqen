using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Endpoints;
using Zurqen.Nucleo.Aplicacion.Empresas;
using Zurqen.Nucleo.Contratos.Permisos;

namespace Zurqen.Nucleo.Endpoints;

/// <summary>
/// Configuración › Empresa: datos fiscales (RF-NUC-06), logotipo (RF-NUC-10) y ajustes (RF-NUC-11) de la empresa activa.
/// </summary>
internal static class EmpresaEndpoints
{
    /// <summary>
    /// Tope de la petición del logotipo: el doble de la imagen más grande, para que una apenas pasada reciba el 400 que
    /// lo explica y una enorme se corte (413) sin leerla completa.
    /// </summary>
    public const long BytesMaximosDeLaPeticion = 2 * Dominio.Empresas.Logotipo.BytesMaximos;

    public static void MapearEmpresa(this IEndpointRouteBuilder rutas)
    {
        var g = rutas.MapGroup("/empresa").WithTags("Empresa")
            .RequerirPermiso(PermisoDelNucleo.ConfigurarEmpresa);

        g.MapGet("", async (IManejador<ObtenerEmpresa, EmpresaDto> manejador, CancellationToken ct) =>
            (await manejador.ManejarAsync(new ObtenerEmpresa(), ct)).AHttp(TypedResults.Ok))
            .WithName("ObtenerEmpresa")
            .WithSummary("Datos fiscales y logotipo de la empresa activa.")
            .Produces<EmpresaDto>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        g.MapPut("", async (
                CambiarDatosFiscales comando,
                IManejador<CambiarDatosFiscales, EmpresaDto> manejador,
                CancellationToken ct) =>
            (await manejador.ManejarAsync(comando, ct)).AHttp(TypedResults.Ok))
            .WithName("CambiarDatosFiscales")
            .WithSummary("Cambia los datos fiscales de la empresa activa.")
            .WithDescription(
                "Como están en la constancia de situación fiscal. El régimen y el código postal deben estar vigentes en "
                + "los catálogos del SAT y el régimen, aplicar al tipo de persona del RFC (400 por campo). 409 si otra "
                + "empresa tiene ese RFC. Si cambia, queda en la bitácora con antes y después.")
            .Produces<EmpresaDto>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status409Conflict);

        g.MapGet("/logotipo", async (
                IManejador<ObtenerLogotipo, ImagenDeLogotipo> manejador, HttpContext http, CancellationToken ct) =>
            (await manejador.ManejarAsync(new ObtenerLogotipo(), ct)).AHttp(imagen =>
            {
                // El archivo lo subió una persona: el navegador no debe interpretarlo como otra cosa ni guardarlo para
                // quien use después el mismo equipo.
                http.Response.Headers.XContentTypeOptions = "nosniff";
                http.Response.Headers.CacheControl = "private, no-store";
                return TypedResults.Bytes(imagen.Contenido, imagen.TipoDeContenido);
            }))
            .WithName("ObtenerLogotipo")
            .WithSummary("La imagen del logotipo de la empresa activa (PNG o JPEG).")
            .Produces<Stream>(StatusCodes.Status200OK, "image/png", "image/jpeg")
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);

        g.MapPut("/logotipo", async (
                IFormFile? archivo, IManejador<CambiarLogotipo, EmpresaDto> manejador, CancellationToken ct) =>
            (await manejador.ManejarAsync(new CambiarLogotipo(await LeerAsync(archivo, ct)), ct)).AHttp(TypedResults.Ok))
            .WithName("CambiarLogotipo")
            .WithSummary("Sube o reemplaza el logotipo de la empresa activa.")
            .WithDescription(
                "multipart/form-data con la imagen en el campo archivo: PNG o JPEG de hasta 1 MB. El tipo se reconoce "
                + "por el contenido, no por el nombre. Queda en la bitácora.")
            // La cookie de sesión va protegida por el encabezado X-Zurqen (S1, D8), que un formulario ajeno no puede mandar.
            .DisableAntiforgery()
            .WithMetadata(new RequestSizeLimitAttribute(BytesMaximosDeLaPeticion))
            .Produces<EmpresaDto>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status413PayloadTooLarge);

        g.MapPut("/numero-de-empleado-obligatorio", async (
                CambiarNumeroDeEmpleadoObligatorio comando,
                IManejador<CambiarNumeroDeEmpleadoObligatorio, AjustesDeEmpresaDto> manejador,
                CancellationToken ct) =>
            (await manejador.ManejarAsync(comando, ct)).AHttp(TypedResults.Ok))
            .WithName("CambiarNumeroDeEmpleadoObligatorio")
            .WithSummary("Enciende o apaga \"El número de empleado es obligatorio\" en la empresa activa.")
            .WithDescription(
                "Encendido, el número de empleado se exige al dar de alta y al editar a una persona; a quien aún no lo "
                + "tiene no se le impide entrar. El valor también viaja en la sesión. Si cambia, queda en la bitácora "
                + "con antes y después.")
            .Produces<AjustesDeEmpresaDto>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);
    }

    private static async Task<byte[]> LeerAsync(IFormFile? archivo, CancellationToken ct)
    {
        if (archivo is null)
        {
            return [];
        }

        using var memoria = new MemoryStream();
        await archivo.CopyToAsync(memoria, ct);
        return memoria.ToArray();
    }
}
