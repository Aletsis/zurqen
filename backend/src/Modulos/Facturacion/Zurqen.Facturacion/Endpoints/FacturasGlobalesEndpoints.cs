using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Endpoints;
using Zurqen.Facturacion.Aplicacion.Facturas;
using Zurqen.Facturacion.Contratos.Permisos;

namespace Zurqen.Facturacion.Endpoints;

/// <summary>
/// RF-FAC-14 y 15: capturar la factura global. Una vez guardada es una factura más: se consulta, se timbra, se descarga y se elimina
/// en /facturas.
/// </summary>
internal static class FacturasGlobalesEndpoints
{
    public static void MapearFacturasGlobales(this IEndpointRouteBuilder rutas)
    {
        var g = rutas.MapGroup("/facturas-globales").WithTags("Facturas globales").RequerirPermiso(PermisoDeFacturacion.Timbrar);

        g.MapPost("/calcular", async (
                CalcularFacturaGlobal comando, IManejador<CalcularFacturaGlobal, TotalesDto> manejador, CancellationToken ct) =>
            (await manejador.ManejarAsync(comando, ct)).AHttp(TypedResults.Ok))
            .WithName("CalcularFacturaGlobal")
            .WithSummary("Separa el IVA de unas ventas y las suma, sin guardar nada.")
            .WithDescription("Con las mismas reglas que al guardar; los errores van en su venta (ventas.0.total).")
            .Produces<TotalesDto>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        g.MapPost("/leer-archivo", async (
                IFormFile? archivo,
                [FromForm] Guid? sucursalId,
                [FromForm] Guid? facturaId,
                IManejador<LeerVentasDeArchivo, VentasDeArchivoDto> manejador,
                CancellationToken ct) =>
            (await manejador.ManejarAsync(new LeerVentasDeArchivo(await archivo.LeerAsync(ct), sucursalId, facturaId), ct))
                .AHttp(TypedResults.Ok))
            .WithName("LeerVentasDeArchivo")
            .WithSummary("Lee y revisa las ventas de un archivo de Excel o CSV, sin guardar nada.")
            .WithDescription(
                "multipart/form-data con el archivo en el campo archivo, de hasta 2 MB. Su primera fila lleva los encabezados Folio, Total "
                + "(con IVA incluido) e IVA (16, 8, 0 o Exento). Si hay errores responde 400 con todos en archivo, cada uno con su fila. "
                + "Con sucursalId también revisa que las ventas no estén en otra factura global; facturaId es la que se edita.")
            // La cookie de sesión va protegida por el encabezado X-Zurqen (S1, D8), que un formulario ajeno no puede mandar.
            .DisableAntiforgery()
            // El doble: uno apenas pasado recibe el 400 que lo explica y uno enorme se corta sin leerlo completo.
            .WithMetadata(new RequestSizeLimitAttribute(2 * LeerVentasDeArchivoManejador.BytesMaximos))
            .Produces<VentasDeArchivoDto>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status413PayloadTooLarge);

        g.MapPost("/", async (
                FacturaGlobalCapturada datos, IManejador<CrearFacturaGlobal, FacturaDto> manejador, HttpContext http, CancellationToken ct) =>
            (await manejador.ManejarAsync(new CrearFacturaGlobal(datos), ct)).AHttp(f =>
                TypedResults.Created($"{http.Request.Path.Value!.Replace("/facturas-globales", "/facturas").TrimEnd('/')}/{f.Id}", f)))
            .WithName("CrearFacturaGlobal")
            .WithSummary("Guarda un borrador de factura global, con las ventas de un periodo a quien no pidió factura.")
            .WithDescription(
                "Cada venta lleva su folio y su total con IVA incluido. Desde que se guarda queda apartada: no puede ir en otra factura "
                + "global de la misma sucursal, salvo que esta se elimine o se descarte. No toma folio. Queda en la bitácora.")
            .Produces<FacturaDto>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status409Conflict);

        g.MapPut("/{id:guid}", async (
                Guid id, FacturaGlobalCapturada datos, IManejador<EditarFacturaGlobal, FacturaDto> manejador, CancellationToken ct) =>
            (await manejador.ManejarAsync(new EditarFacturaGlobal(id, datos), ct)).AHttp(TypedResults.Ok))
            .WithName("EditarFacturaGlobal")
            .WithSummary("Reemplaza una factura global sin timbrar con lo capturado.")
            .WithDescription(
                "Admite un borrador, una rechazada o una vencida que el PAC no timbró, que conserva su folio, su sucursal y su serie. Si "
                + "cambia, queda en la bitácora con antes y después.")
            .Produces<FacturaDto>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);
    }
}
