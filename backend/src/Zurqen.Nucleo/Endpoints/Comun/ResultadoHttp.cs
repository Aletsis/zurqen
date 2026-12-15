using Microsoft.AspNetCore.Http;
using Zurqen.Nucleo.Dominio.Comun;

namespace Zurqen.Nucleo.Endpoints.Comun;

/// <summary>
/// Traduce los resultados de los casos de uso a respuestas HTTP. Es el único lugar
/// que decide qué código y qué ProblemDetails (RFC 9457) corresponde a cada tipo de error.
/// </summary>
public static class ResultadoHttp
{
    public static IResult AHttp<T>(this Resultado<T> resultado, Func<T, IResult> alTenerExito) =>
        resultado.EsExito ? alTenerExito(resultado.Valor) : resultado.Error!.AHttp();

    public static IResult AHttp(this Error error) => error switch
    {
        ErrorDeValidacion v => TypedResults.ValidationProblem(
            v.Errores.ToDictionary(), title: v.Mensaje),
        ErrorDeConflicto c => Problema(StatusCodes.Status409Conflict, "Conflicto", c.Mensaje),
        ErrorNoEncontrado n => Problema(StatusCodes.Status404NotFound, "No encontrado", n.Mensaje),
        ErrorDeRegla r => Problema(StatusCodes.Status422UnprocessableEntity, "Regla de negocio", r.Mensaje),
        _ => throw new ArgumentOutOfRangeException(nameof(error), error.GetType().Name, "Tipo de error sin traducción a HTTP."),
    };

    private static IResult Problema(int estado, string titulo, string detalle) =>
        TypedResults.Problem(title: titulo, detail: detalle, statusCode: estado);
}
