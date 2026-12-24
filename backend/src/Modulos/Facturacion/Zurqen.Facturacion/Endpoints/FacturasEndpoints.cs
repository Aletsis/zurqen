using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Endpoints;
using Zurqen.Facturacion.Aplicacion.Archivos;
using Zurqen.Facturacion.Aplicacion.Facturas;
using Zurqen.Facturacion.Aplicacion.Timbrado;
using Zurqen.Facturacion.Contratos.Permisos;

namespace Zurqen.Facturacion.Endpoints;

/// <summary>RF-FAC-01: las facturas de la empresa activa (Facturación › Facturas).</summary>
internal static class FacturasEndpoints
{
    public static void MapearFacturas(this IEndpointRouteBuilder rutas)
    {
        var g = rutas.MapGroup("/facturas").WithTags("Facturas");
        var lectura = g.MapGroup("/").RequerirAlgunPermiso(PermisoDeFacturacion.VerFacturas, PermisoDeFacturacion.Timbrar);
        var captura = g.MapGroup("/").RequerirPermiso(PermisoDeFacturacion.Timbrar);

        lectura.MapGet("/", async (
                string? buscar,
                string? cursor,
                int? limite,
                bool? porAtender,
                IManejador<ListarFacturas, Pagina<FacturaDeListaDto>> manejador,
                CancellationToken ct) =>
            (await manejador.ManejarAsync(new ListarFacturas(buscar, cursor, limite, porAtender == true), ct)).AHttp(TypedResults.Ok))
            .WithName("ListarFacturas")
            .WithSummary("Facturas de la empresa activa, de la más reciente a la más antigua.")
            .WithDescription(
                "buscar: palabras de los nombres o del RFC del cliente, o el folio, sin importar acentos ni mayúsculas. "
                + "porAtender: solo las rechazadas, las vencidas y las detenidas por la cuenta del PAC.")
            .Produces<Pagina<FacturaDeListaDto>>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        lectura.MapGet("/avisos", async (
                IManejador<ObtenerAvisosDeTimbrado, AvisosDeTimbradoDto> manejador, CancellationToken ct) =>
            (await manejador.ManejarAsync(new ObtenerAvisosDeTimbrado(), ct)).AHttp(TypedResults.Ok))
            .WithName("ObtenerAvisosDeTimbrado")
            .WithSummary("Cuántas facturas necesitan que alguien las atienda y por qué está detenido el timbrado, si lo está.")
            .Produces<AvisosDeTimbradoDto>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        lectura.MapGet("/{id:guid}", async (
                Guid id, IManejador<ObtenerFactura, FacturaDto> manejador, CancellationToken ct) =>
            (await manejador.ManejarAsync(new ObtenerFactura(id), ct)).AHttp(TypedResults.Ok))
            .WithName("ObtenerFactura")
            .WithSummary("Una factura con sus partidas, sus totales y lo que hoy impediría timbrarla.")
            .Produces<FacturaDto>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);

        lectura.MapGet("/{id:guid}/xml", async (
                Guid id, IManejador<DescargarXml, ArchivoDeFactura> manejador, HttpContext http, CancellationToken ct) =>
            (await manejador.ManejarAsync(new DescargarXml(id), ct)).AHttp(a => Descarga(a, "application/xml", http)))
            .WithName("DescargarXmlDeFactura")
            .WithSummary("El CFDI timbrado, tal como lo regresó el PAC: es el documento legal.")
            .Produces<Stream>(StatusCodes.Status200OK, "application/xml")
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        lectura.MapGet("/{id:guid}/pdf", async (
                Guid id, IManejador<DescargarPdf, ArchivoDeFactura> manejador, HttpContext http, CancellationToken ct) =>
            (await manejador.ManejarAsync(new DescargarPdf(id), ct)).AHttp(a => Descarga(a, "application/pdf", http)))
            .WithName("DescargarPdfDeFactura")
            .WithSummary("La representación impresa del CFDI timbrado.")
            .WithDescription("En el ambiente de pruebas, cada página dice SIN VALIDEZ FISCAL.")
            .Produces<Stream>(StatusCodes.Status200OK, "application/pdf")
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        captura.MapGet("/opciones", async (
                IManejador<ObtenerOpcionesDeFactura, IReadOnlyList<SucursalParaFacturarDto>> manejador,
                CancellationToken ct) =>
            (await manejador.ManejarAsync(new ObtenerOpcionesDeFactura(), ct)).AHttp(TypedResults.Ok))
            .WithName("ObtenerOpcionesDeFactura")
            .WithSummary("Las sucursales activas con sus series de facturas, para elegirlas al capturar.")
            .Produces<IReadOnlyList<SucursalParaFacturarDto>>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        captura.MapPost("/calcular", async (
                CalcularFactura comando,
                IManejador<CalcularFactura, FacturaCalculadaDto> manejador,
                CancellationToken ct) =>
            (await manejador.ManejarAsync(comando, ct)).AHttp(TypedResults.Ok))
            .WithName("CalcularFactura")
            .WithSummary("Calcula los importes, los impuestos y el total de unas partidas, sin guardar nada.")
            .WithDescription("Con las mismas reglas que al guardar; los errores van en su partida (partidas.0.cantidad).")
            .Produces<FacturaCalculadaDto>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        captura.MapPost("/", async (
                FacturaCapturada datos, IManejador<CrearFactura, FacturaDto> manejador, HttpContext http, CancellationToken ct) =>
            (await manejador.ManejarAsync(new CrearFactura(datos), ct)).AHttp(f =>
                TypedResults.Created($"{http.Request.Path.Value!.TrimEnd('/')}/{f.Id}", f)))
            .WithName("CrearFactura")
            .WithSummary("Guarda un borrador de factura.")
            .WithDescription(
                "Copia los datos fiscales del cliente y los de cada producto: si después cambian, la factura no. El precio que "
                + "se propone es el del catálogo; otro distinto exige CambiarPrecios. Lo que hoy impediría timbrarla va en "
                + "avisos y no impide guardarla. No toma folio. Queda en la bitácora.")
            .Produces<FacturaDto>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        captura.MapPut("/{id:guid}", async (
                Guid id, FacturaCapturada datos, IManejador<EditarFactura, FacturaDto> manejador, CancellationToken ct) =>
            (await manejador.ManejarAsync(new EditarFactura(id, datos), ct)).AHttp(TypedResults.Ok))
            .WithName("EditarFactura")
            .WithSummary("Reemplaza una factura sin timbrar con lo capturado y con los datos de hoy de su cliente y sus productos.")
            .WithDescription(
                "Con las mismas reglas que al crearla, salvo que conserva los precios que ya tenía y lo que se dio de baja "
                + "después. Además de un borrador, admite una rechazada o una vencida que el PAC no timbró: conserva su folio, "
                + "su sucursal y su serie. Si cambia, queda en la bitácora con antes y después.")
            .Produces<FacturaDto>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        captura.MapDelete("/{id:guid}", async (
                Guid id, IManejador<EliminarFactura, SinContenido> manejador, CancellationToken ct) =>
            (await manejador.ManejarAsync(new EliminarFactura(id), ct)).AHttp(_ => TypedResults.NoContent()))
            .WithName("EliminarFactura")
            .WithSummary("Elimina un borrador, que no tiene folio ni validez fiscal.")
            .WithDescription("Cómo era queda en la bitácora.")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        captura.MapPost("/{id:guid}/timbrar", async (
                Guid id,
                [FromHeader(Name = "Idempotency-Key")] string? clave,
                IManejador<EmitirFactura, FacturaDto> manejador,
                CancellationToken ct) =>
            (await manejador.ManejarAsync(new EmitirFactura(id, clave), ct)).AHttp(TypedResults.Ok))
            .WithName("TimbrarFactura")
            .WithSummary("Le da folio a la factura, la sella con el CSD de la empresa y la deja por timbrar.")
            .WithDescription(
                "Exige Idempotency-Key, de 1 a 100 caracteres: repetir la petición con la misma regresa la factura ya emitida, sin "
                + "tomar otro folio. Si algo impide timbrarla, responde 422 con todos los motivos, que son los avisos del "
                + "borrador. Una rechazada o vencida se sella otra vez con la fecha de hoy y conserva su folio. El Worker la manda "
                + "al PAC: su estado se consulta después. Mientras tanto no se edita ni se elimina. Queda en la bitácora.")
            .Produces<FacturaDto>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        captura.MapPost("/{id:guid}/reintentar", async (
                Guid id, IManejador<ReintentarTimbrado, FacturaDto> manejador, CancellationToken ct) =>
            (await manejador.ManejarAsync(new ReintentarTimbrado(id), ct)).AHttp(TypedResults.Ok))
            .WithName("ReintentarTimbrado")
            .WithSummary("Le pregunta otra vez al PAC, sin esperar al próximo intento.")
            .WithDescription(
                "Con el mismo XML: si el PAC ya la había timbrado, regresa ese timbre. Si el timbrado estaba detenido por la cuenta "
                + "del PAC, lo reanuda. Queda en la bitácora.")
            .Produces<FacturaDto>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        captura.MapPost("/{id:guid}/descartar", async (
                Guid id,
                DescarteCapturado datos,
                IManejador<DescartarFactura, FacturaDto> manejador,
                CancellationToken ct) =>
            (await manejador.ManejarAsync(new DescartarFactura(id, datos.Motivo), ct)).AHttp(TypedResults.Ok))
            .WithName("DescartarFactura")
            .WithSummary("Da por terminada una factura rechazada, o vencida sin timbre, que no se va a emitir.")
            .WithDescription("Conserva su folio y su motivo, y ya no se puede timbrar. Queda en la bitácora.")
            .Produces<FacturaDto>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);
    }

    /// <summary>Son datos fiscales: el navegador no los guarda para quien use después el mismo equipo.</summary>
    private static FileContentHttpResult Descarga(ArchivoDeFactura archivo, string tipo, HttpContext http)
    {
        http.Response.Headers.XContentTypeOptions = "nosniff";
        http.Response.Headers.CacheControl = "private, no-store";
        return TypedResults.File(archivo.Contenido, tipo, archivo.Nombre);
    }
}
