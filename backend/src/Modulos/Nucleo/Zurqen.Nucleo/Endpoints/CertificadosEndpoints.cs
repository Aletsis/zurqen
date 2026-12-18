using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Endpoints;
using Zurqen.Nucleo.Aplicacion.Certificados;
using Zurqen.Nucleo.Contratos.Permisos;
using Zurqen.Nucleo.Dominio.Certificados;

namespace Zurqen.Nucleo.Endpoints;

/// <summary>Configuración › CSD y e.firma de la empresa activa (RF-NUC-07, RF-NUC-08).</summary>
internal static class CertificadosEndpoints
{
    /// <summary>
    /// Alcanza para los dos archivos más grandes que se aceptan. Es menor que lo que ASP.NET Core guarda en memoria por
    /// archivo, así que la llave nunca se escribe en un temporal del disco (RNF-SEG-03).
    /// </summary>
    public const long BytesMaximosDeLaPeticion = 48 * 1024;

    public static void MapearCertificados(this IEndpointRouteBuilder rutas)
    {
        var g = rutas.MapGroup("/certificados").WithTags("Certificados")
            .RequerirPermiso(PermisoDelNucleo.ConfigurarCertificados);

        g.MapGet("", async (IManejador<ObtenerCertificados, CertificadosDto> manejador, CancellationToken ct) =>
            (await manejador.ManejarAsync(new ObtenerCertificados(), ct)).AHttp(TypedResults.Ok))
            .WithName("ObtenerCertificados")
            .WithSummary("El CSD y la e.firma en uso, con su vigencia y los días que les quedan.")
            .WithDescription("Solo datos públicos: nunca regresa la llave privada ni la contraseña.")
            .Produces<CertificadosDto>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        MapearSubida(g, "/csd", TipoDeCertificado.Csd)
            .WithName("SubirCsd")
            .WithSummary("Sube o reemplaza el CSD de la empresa activa.");
        MapearSubida(g, "/efirma", TipoDeCertificado.EFirma)
            .WithName("SubirEFirma")
            .WithSummary("Sube o reemplaza la e.firma de la empresa activa.");
    }

    private static RouteHandlerBuilder MapearSubida(IEndpointRouteBuilder rutas, string ruta, TipoDeCertificado tipo) =>
        rutas.MapPost(ruta, async (
                IFormFile? certificado,
                IFormFile? llave,
                [FromForm] string? contrasena,
                IManejador<SubirCertificado, CertificadoDto> manejador,
                CancellationToken ct) =>
            (await manejador.ManejarAsync(
                new SubirCertificado(tipo, await certificado.LeerAsync(ct), await llave.LeerAsync(ct), contrasena), ct))
                .AHttp(TypedResults.Ok))
            .WithDescription(
                "multipart/form-data con el .cer en certificado, el .key en llave y su contraseña en contrasena (400 por "
                + "campo si falta alguno o no es lo que dice ser). 422 si es del otro tipo, de otro RFC, no está vigente, la "
                + "contraseña no abre la llave o la llave no corresponde. La llave y la contraseña se guardan cifradas. El "
                + "anterior deja de usarse, pero se conserva. Queda en la bitácora.")
            // La cookie de sesión va protegida por el encabezado X-Zurqen (S1, D8), que un formulario ajeno no puede mandar.
            .DisableAntiforgery()
            .WithMetadata(new RequestSizeLimitAttribute(BytesMaximosDeLaPeticion))
            .Produces<CertificadoDto>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status413PayloadTooLarge)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
}
