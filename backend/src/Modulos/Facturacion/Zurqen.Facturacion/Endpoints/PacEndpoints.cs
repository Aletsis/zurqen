using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Endpoints;
using Zurqen.Facturacion.Aplicacion.Pac;
using Zurqen.Facturacion.Contratos.Permisos;

namespace Zurqen.Facturacion.Endpoints;

/// <summary>RF-FAC-10: con qué PAC timbra la empresa activa (Configuración › PAC).</summary>
internal static class PacEndpoints
{
    public static void MapearPac(this IEndpointRouteBuilder rutas)
    {
        var g = rutas.MapGroup("/pac").WithTags("PAC").RequerirPermiso(PermisoDeFacturacion.ConfigurarPac);

        g.MapGet("", async (IManejador<ObtenerPac, PacDto> manejador, CancellationToken ct) =>
            (await manejador.ManejarAsync(new ObtenerPac(), ct)).AHttp(TypedResults.Ok))
            .WithName("ObtenerPac")
            .WithSummary("Los PAC que se pueden elegir y la cuenta con la que timbra la empresa.")
            .WithDescription("Nunca regresa el token ni la contraseña.")
            .Produces<PacDto>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        g.MapPut("", async (
                PacCapturado datos, IManejador<GuardarPac, CuentaDePacDto> manejador, CancellationToken ct) =>
            (await manejador.ManejarAsync(new GuardarPac(datos), ct)).AHttp(TypedResults.Ok))
            .WithName("GuardarPac")
            .WithSummary("Guarda con qué PAC, en qué ambiente y con qué credenciales timbra la empresa.")
            .WithDescription(
                "El token o la contraseña se guarda cifrado; vacío conserva el que ya estaba, si nada más cambia. No comprueba las "
                + "credenciales. Lo que ya estaba por timbrar termina con el PAC que tenía. Si el timbrado estaba detenido por la "
                + "cuenta, se reanuda. Queda en la bitácora, sin las credenciales.")
            .Produces<CuentaDePacDto>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status409Conflict);

        g.MapPost("/probar", async (
                PacCapturado datos, IManejador<ProbarPac, PruebaDePacDto> manejador, CancellationToken ct) =>
            (await manejador.ManejarAsync(new ProbarPac(datos), ct)).AHttp(TypedResults.Ok))
            .WithName("ProbarPac")
            .WithSummary("Comprueba con el PAC las credenciales capturadas, sin guardarlas ni timbrar nada.")
            .WithDescription("Si no sirven, responde 200 con el motivo en problema. Vacías, prueba las guardadas.")
            .Produces<PruebaDePacDto>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);
    }
}
