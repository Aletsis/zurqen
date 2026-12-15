using System.Security.Claims;
using Zurqen.Compartido.Infraestructura;

namespace Zurqen.Api.Multiempresa;

/// <summary>
/// Resuelve la empresa activa y la persona de cada petición a partir de la cookie de sesión.
/// Producción: el claim <c>empresa_id</c> de la sesión de ASP.NET Core Identity.
/// Desarrollo: si no hay sesión, además acepta el encabezado <c>X-Empresa-Id</c>, nunca fuera de Development.
/// </summary>
public sealed class EmpresaActualMiddleware(RequestDelegate next, IHostEnvironment env)
{
    public const string Claim = ClaimsDeSesion.Empresa;
    public const string EncabezadoDesarrollo = "X-Empresa-Id";

    public async Task InvokeAsync(HttpContext context, EmpresaActual empresaActual, UsuarioActual usuarioActual)
    {
        if (Guid.TryParse(context.User.FindFirstValue(ClaimTypes.NameIdentifier), out var usuarioId))
        {
            usuarioActual.Establecer(usuarioId);
        }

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
