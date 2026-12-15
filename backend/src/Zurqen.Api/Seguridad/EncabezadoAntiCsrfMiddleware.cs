namespace Zurqen.Api.Seguridad;

/// <summary>
/// S1, D8: los métodos que cambian estado en <c>/api</c> exigen el encabezado <see cref="Encabezado"/>. Un formulario
/// o un enlace de otro sitio no puede ponerlo, y una petición con encabezados propios desde otro origen necesita una
/// verificación CORS previa que solo pasan los orígenes configurados. Junto con la cookie <c>SameSite=Strict</c>,
/// evita que otro sitio actúe con la sesión de la persona.
/// </summary>
public sealed class EncabezadoAntiCsrfMiddleware(RequestDelegate next)
{
    public const string Encabezado = "X-Zurqen";

    public const string Mensaje =
        "Falta el encabezado X-Zurqen: la API solo acepta cambios desde la aplicación de ZURQEN.";

    public Task InvokeAsync(HttpContext context)
    {
        var metodo = context.Request.Method;
        var cambiaEstado = !(HttpMethods.IsGet(metodo) || HttpMethods.IsHead(metodo) || HttpMethods.IsOptions(metodo));

        if (cambiaEstado
            && context.Request.Path.StartsWithSegments("/api")
            && !context.Request.Headers.ContainsKey(Encabezado))
        {
            return TypedResults.Problem(
                    title: "Petición rechazada", detail: Mensaje, statusCode: StatusCodes.Status400BadRequest)
                .ExecuteAsync(context);
        }

        return next(context);
    }
}
