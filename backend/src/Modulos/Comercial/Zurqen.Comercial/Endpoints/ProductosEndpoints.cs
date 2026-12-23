using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Zurqen.Comercial.Aplicacion.Productos;
using Zurqen.Comercial.Contratos.Permisos;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Endpoints;

namespace Zurqen.Comercial.Endpoints;

/// <summary>RF-COM-03: los productos y servicios de la empresa activa (Comercial › Productos y servicios).</summary>
internal static class ProductosEndpoints
{
    public static void MapearProductos(this IEndpointRouteBuilder rutas)
    {
        var g = rutas.MapGroup("/productos").WithTags("Productos y servicios");
        var lectura = g.MapGroup("/")
            .RequerirAlgunPermiso(
                PermisoComercial.VerProductos, PermisoComercial.AdministrarProductos, PermisoComercial.CambiarPrecios);
        var escritura = g.MapGroup("/").RequerirPermiso(PermisoComercial.AdministrarProductos);

        lectura.MapGet("/", async (
                string? buscar,
                string? cursor,
                int? limite,
                IManejador<ListarProductos, Pagina<ProductoDto>> manejador,
                CancellationToken ct) =>
            (await manejador.ManejarAsync(new ListarProductos(buscar, cursor, limite), ct)).AHttp(TypedResults.Ok))
            .WithName("ListarProductos")
            .WithSummary("Productos y servicios activos de la empresa activa, en orden de alta.")
            .WithDescription(
                "buscar: palabras del número de identificación, de la descripción o de la clave del SAT, sin importar "
                + "acentos ni mayúsculas.")
            .Produces<Pagina<ProductoDto>>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        escritura.MapPost("/", async (
                ProductoCapturado datos, IManejador<CrearProducto, ProductoDto> manejador, CancellationToken ct) =>
            (await manejador.ManejarAsync(new CrearProducto(datos), ct))
                .AHttp(p => TypedResults.Created((string?)null, p)))
            // Además de AdministrarProductos: el alta pone el precio.
            .RequerirPermiso(PermisoComercial.CambiarPrecios)
            .WithName("CrearProducto")
            .WithSummary("Da de alta un producto o servicio en la empresa activa.")
            .WithDescription(
                "El precio va en pesos, antes de impuestos, como texto y mayor que cero, con hasta seis decimales. La clave "
                + "de producto o servicio, la de unidad, el objeto de impuesto y la tasa de IVA deben estar vigentes en los "
                + "catálogos del SAT. Con el objeto de impuesto 02 el IVA es obligatorio, y con 01, 03 o 04 va null; los "
                + "demás todavía no se admiten. Exige AdministrarProductos y CambiarPrecios. Queda en la bitácora.")
            .Produces<ProductoDto>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        escritura.MapPut("/{id:guid}", async (
                Guid id,
                CambiosDeProducto datos,
                IManejador<EditarProducto, ProductoDto> manejador,
                CancellationToken ct) =>
            (await manejador.ManejarAsync(new EditarProducto(id, datos), ct)).AHttp(TypedResults.Ok))
            .WithName("EditarProducto")
            .WithSummary("Cambia los datos de un producto o servicio activo, salvo su precio.")
            .WithDescription(
                "Con las mismas reglas del alta. Los documentos que ya lo usaron no cambian. Si cambia, queda en la bitácora "
                + "con antes y después.")
            .Produces<ProductoDto>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);

        g.MapPut("/{id:guid}/precio", async (
                Guid id,
                PrecioCapturado cuerpo,
                IManejador<CambiarPrecio, ProductoDto> manejador,
                CancellationToken ct) =>
            (await manejador.ManejarAsync(new CambiarPrecio(id, cuerpo.PrecioUnitario), ct)).AHttp(TypedResults.Ok))
            .RequerirPermiso(PermisoComercial.CambiarPrecios)
            .WithName("CambiarPrecioDeProducto")
            .WithSummary("Cambia solo el precio de un producto o servicio activo.")
            .WithDescription(
                "En pesos, antes de impuestos, como texto y mayor que cero, con hasta seis decimales. Los documentos que ya lo "
                + "usaron no cambian. Si cambia, queda en la bitácora con antes y después.")
            .Produces<ProductoDto>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);

        escritura.MapPost("/{id:guid}/desactivar", async (
                Guid id, IManejador<DesactivarProducto, SinContenido> manejador, CancellationToken ct) =>
            (await manejador.ManejarAsync(new DesactivarProducto(id), ct)).AHttp(_ => TypedResults.NoContent()))
            .WithName("DesactivarProducto")
            .WithSummary("Da de baja un producto o servicio; los documentos que lo usaron lo conservan.")
            .WithDescription("Deja de listarse. Queda en la bitácora.")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);
    }
}
