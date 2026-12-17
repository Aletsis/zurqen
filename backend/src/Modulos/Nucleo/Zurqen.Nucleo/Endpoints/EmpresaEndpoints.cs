using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Endpoints;
using Zurqen.Nucleo.Aplicacion.Empresas;
using Zurqen.Nucleo.Contratos.Permisos;

namespace Zurqen.Nucleo.Endpoints;

/// <summary>
/// Ajustes de la empresa activa (RF-NUC-11). Los datos fiscales, las series, el CSD y el logotipo llegan con
/// Configuración › Empresa en el S2.
/// </summary>
internal static class EmpresaEndpoints
{
    public static void MapearEmpresa(this IEndpointRouteBuilder rutas)
    {
        var g = rutas.MapGroup("/empresa").WithTags("Empresa")
            .RequerirPermiso(PermisoDelNucleo.ConfigurarEmpresa);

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
}
