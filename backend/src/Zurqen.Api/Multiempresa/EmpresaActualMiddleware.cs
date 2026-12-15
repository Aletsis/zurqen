using Zurqen.Nucleo.Aplicacion.Multiempresa;
using Zurqen.Nucleo.Infraestructura.Multiempresa;

namespace Zurqen.Api.Multiempresa;

/// <summary>
/// Resuelve la empresa activa de cada petición.
/// Producción: el claim <c>empresa_id</c> de la sesión de ASP.NET Core Identity (llega en el S1).
/// Desarrollo: además acepta el encabezado <c>X-Empresa-Id</c>, nunca fuera de Development.
/// </summary>
public sealed class EmpresaActualMiddleware(RequestDelegate next, IHostEnvironment env)
{
    public const string Claim = "empresa_id";
    public const string EncabezadoDesarrollo = "X-Empresa-Id";

    public async Task InvokeAsync(HttpContext context, EmpresaActual empresaActual)
    {
        var valor = context.User.FindFirst(Claim)?.Value;

        if (valor is null && env.IsDevelopment())
        {
            valor = context.Request.Headers[EncabezadoDesarrollo].FirstOrDefault();
        }

        if (valor is not null)
        {
            if (!Guid.TryParse(valor, out var empresaId) || empresaId == Guid.Empty)
            {
                await Results.Problem(
                    title: "Empresa inválida",
                    detail: "El identificador de empresa no es un UUID válido.",
                    statusCode: StatusCodes.Status400BadRequest).ExecuteAsync(context);
                return;
            }

            empresaActual.Establecer(empresaId);
        }

        await next(context);
    }
}

public static class RequerirEmpresaExtensions
{
    /// <summary>Rechaza con 400 las peticiones del grupo que no traen empresa activa.</summary>
    public static RouteGroupBuilder RequerirEmpresa(this RouteGroupBuilder group)
    {
        group.AddEndpointFilter(async (ctx, next) =>
        {
            var empresa = ctx.HttpContext.RequestServices.GetRequiredService<IEmpresaActual>();
            if (empresa.EmpresaId is null)
            {
                return Results.Problem(
                    title: "Falta la empresa activa",
                    detail: "Selecciona una empresa antes de continuar.",
                    statusCode: StatusCodes.Status400BadRequest);
            }

            return await next(ctx);
        });
        return group;
    }
}
