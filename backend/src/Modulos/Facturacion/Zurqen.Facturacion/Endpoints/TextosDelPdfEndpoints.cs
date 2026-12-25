using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Endpoints;
using Zurqen.Facturacion.Aplicacion.Textos;
using Zurqen.Facturacion.Contratos.Permisos;

namespace Zurqen.Facturacion.Endpoints;

/// <summary>RF-FAC-13: los textos del PDF de las facturas (Configuración › Textos del PDF).</summary>
internal static class TextosDelPdfEndpoints
{
    public static void MapearTextosDelPdf(this IEndpointRouteBuilder rutas)
    {
        var g = rutas.MapGroup("/textos-del-pdf")
            .WithTags("Textos del PDF")
            .RequerirPermiso(PermisoDeFacturacion.ConfigurarTextosDelPdf);

        g.MapGet("", async (IManejador<ObtenerTextosDelPdf, TextosDelPdfDto> manejador, CancellationToken ct) =>
            (await manejador.ManejarAsync(new ObtenerTextosDelPdf(), ct)).AHttp(TypedResults.Ok))
            .WithName("ObtenerTextosDelPdf")
            .WithSummary("Qué textos llevan los PDF de las facturas de la empresa.")
            .WithDescription("Sin configurar, solo se muestran las observaciones de cada factura.")
            .Produces<TextosDelPdfDto>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        g.MapPut("", async (
                TextosDelPdfDto datos, IManejador<GuardarTextosDelPdf, TextosDelPdfDto> manejador, CancellationToken ct) =>
            (await manejador.ManejarAsync(new GuardarTextosDelPdf(datos), ct)).AHttp(TypedResults.Ok))
            .WithName("GuardarTextosDelPdf")
            .WithSummary("Guarda qué textos se muestran y qué dicen.")
            .WithDescription(
                "Vale para las facturas que se emitan desde ahora: cada una guarda una copia al emitirse. Un texto que no se muestra "
                + "se conserva. Queda en la bitácora.")
            .Produces<TextosDelPdfDto>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status409Conflict);
    }
}
