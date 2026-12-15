using Microsoft.AspNetCore.Http;
using Zurqen.Compartido.Dominio;

namespace Zurqen.Compartido.Endpoints;

/// <summary>
/// Traduce los resultados de los casos de uso a respuestas HTTP. Es el único lugar
/// que decide qué código y qué ProblemDetails (RFC 9457) corresponde a cada tipo de error.
/// </summary>
public static class ResultadoHttp
{
    /// <summary>Extensión del ProblemDetails de una cuenta bloqueada con la hora de desbloqueo (UTC, ISO 8601).</summary>
    public const string CampoDeDesbloqueo = "desbloqueoEn";

    public static IResult AHttp<T>(this Resultado<T> resultado, Func<T, IResult> alTenerExito) =>
        resultado.EsExito ? alTenerExito(resultado.Valor) : resultado.Error!.AHttp();

    public static IResult AHttp(this Error error) => error switch
    {
        ErrorDeValidacion v => TypedResults.ValidationProblem(
            v.Errores.ToDictionary(), title: v.Mensaje),
        ErrorDeConflicto c => Problema(StatusCodes.Status409Conflict, "Conflicto", c.Mensaje),
        ErrorNoEncontrado n => Problema(StatusCodes.Status404NotFound, "No encontrado", n.Mensaje),
        ErrorDeRegla r => Problema(StatusCodes.Status422UnprocessableEntity, "Regla de negocio", r.Mensaje),
        ErrorDeAutenticacion a => Problema(StatusCodes.Status401Unauthorized, "Sesión no válida", a.Mensaje),
        ErrorDeAcceso a => Problema(StatusCodes.Status403Forbidden, "Acceso denegado", a.Mensaje),
        ErrorDeBloqueo b => TypedResults.Problem(
            title: "Cuenta bloqueada",
            detail: b.Mensaje,
            statusCode: StatusCodes.Status423Locked,
            extensions: new Dictionary<string, object?> { [CampoDeDesbloqueo] = b.Hasta }),
        _ => throw new ArgumentOutOfRangeException(nameof(error), error.GetType().Name, "Tipo de error sin traducción a HTTP."),
    };

    private static IResult Problema(int estado, string titulo, string detalle) =>
        TypedResults.Problem(title: titulo, detail: detalle, statusCode: estado);
}
