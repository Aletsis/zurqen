using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Zurqen.Comercial.Aplicacion.Clientes;
using Zurqen.Comercial.Contratos.Permisos;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Endpoints;

namespace Zurqen.Comercial.Endpoints;

/// <summary>RF-COM-01 y RF-COM-02: los clientes de la empresa activa (Comercial › Clientes).</summary>
internal static class ClientesEndpoints
{
    public static void MapearClientes(this IEndpointRouteBuilder rutas)
    {
        var g = rutas.MapGroup("/clientes").WithTags("Clientes");
        var lectura = g.MapGroup("/")
            .RequerirAlgunPermiso(PermisoComercial.VerClientes, PermisoComercial.AdministrarClientes);
        var escritura = g.MapGroup("/").RequerirPermiso(PermisoComercial.AdministrarClientes);

        lectura.MapGet("/", async (
                string? buscar,
                string? cursor,
                int? limite,
                IManejador<ListarClientes, Pagina<ClienteDto>> manejador,
                CancellationToken ct) =>
            (await manejador.ManejarAsync(new ListarClientes(buscar, cursor, limite), ct)).AHttp(TypedResults.Ok))
            .WithName("ListarClientes")
            .WithSummary("Clientes activos de la empresa activa, en orden de alta.")
            .WithDescription("buscar: palabras del nombre, del RFC o del nombre fiscal, sin importar acentos ni mayúsculas.")
            .Produces<Pagina<ClienteDto>>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        escritura.MapPost("/", async (
                CrearCliente comando, IManejador<CrearCliente, ClienteDto> manejador, CancellationToken ct) =>
            (await manejador.ManejarAsync(comando, ct)).AHttp(c => TypedResults.Created((string?)null, c)))
            .WithName("CrearCliente")
            .WithSummary("Da de alta un cliente en la empresa activa.")
            .WithDescription(
                "Solo el nombre es obligatorio. datosFiscales va completo o no va; sin él no se le puede facturar a su "
                + "nombre. El régimen, el código postal y el uso de CFDI deben estar vigentes en los catálogos del SAT, y "
                + "el régimen y el uso, aplicar al tipo de persona del RFC; CN01 y CP01 no se admiten (400). El RFC no se "
                + "repite entre los clientes activos (409). Queda en la bitácora.")
            .Produces<ClienteDto>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status409Conflict);

        escritura.MapPut("/{id:guid}", async (
                Guid id,
                CambiosDeCliente datos,
                IManejador<EditarCliente, ClienteDto> manejador,
                CancellationToken ct) =>
            (await manejador.ManejarAsync(new EditarCliente(id, datos), ct)).AHttp(TypedResults.Ok))
            .WithName("EditarCliente")
            .WithSummary("Cambia los datos de un cliente activo.")
            .WithDescription("Con las mismas reglas del alta; sin datosFiscales, se quitan los que tenía. Si cambia, queda en la bitácora con antes y después.")
            .Produces<ClienteDto>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        escritura.MapPost("/{id:guid}/desactivar", async (
                Guid id, IManejador<DesactivarCliente, SinContenido> manejador, CancellationToken ct) =>
            (await manejador.ManejarAsync(new DesactivarCliente(id), ct)).AHttp(_ => TypedResults.NoContent()))
            .WithName("DesactivarCliente")
            .WithSummary("Da de baja un cliente; sus datos y documentos se conservan.")
            .WithDescription("Deja de listarse y su RFC puede volver a darse de alta. Queda en la bitácora.")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);
    }
}
