using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace Zurqen.Compartido.Endpoints;

/// <summary>
/// Pone en español los ProblemDetails que escribe ASP.NET Core por su cuenta: una ruta que no existe (404), un método
/// que la ruta no acepta (405), un cuerpo que no es JSON válido o con un campo del tipo equivocado (400), un tipo de
/// contenido no admitido (415) y un error inesperado (500). Solo cambia los que traen el título en inglés del framework
/// y sin detalle; los que arma <see cref="ResultadoHttp"/> (por ejemplo, un 404 de un registro de otra empresa o un
/// 400 de validación) conservan su título y su detalle.
/// </summary>
public static class ProblemasEnEspanol
{
    public const string PeticionMalFormada =
        "La petición no tiene el formato esperado: revisa que el cuerpo sea JSON válido y que cada campo tenga el tipo correcto.";

    public const string RutaInexistente = "La dirección que pediste no existe.";

    public const string MetodoNoPermitido = "La dirección existe, pero no acepta este método.";

    public const string TipoNoAdmitido = "Envía el cuerpo como application/json.";

    public const string ErrorInesperado = "Ocurrió un error inesperado. Intenta de nuevo; si sigue pasando, avisa a soporte.";

    /// <summary>Por código: el título en inglés que pone el framework, y el título y el detalle en español.</summary>
    private static readonly Dictionary<int, (string Ingles, string Titulo, string Detalle)> Traducciones = new()
    {
        [StatusCodes.Status400BadRequest] = ("Bad Request", "Petición mal formada", PeticionMalFormada),
        [StatusCodes.Status404NotFound] = ("Not Found", "No encontrado", RutaInexistente),
        [StatusCodes.Status405MethodNotAllowed] = ("Method Not Allowed", "Método no permitido", MetodoNoPermitido),
        [StatusCodes.Status415UnsupportedMediaType] =
            ("Unsupported Media Type", "Tipo de contenido no admitido", TipoNoAdmitido),
        [StatusCodes.Status500InternalServerError] =
            ("An error occurred while processing your request.", "Error del servidor", ErrorInesperado),
    };

    /// <summary>Registra ProblemDetails con la traducción; la API lo usa en lugar de <c>AddProblemDetails()</c>.</summary>
    public static IServiceCollection AgregarProblemasEnEspanol(this IServiceCollection servicios) =>
        servicios.AddProblemDetails(o => o.CustomizeProblemDetails = Traducir);

    public static void Traducir(ProblemDetailsContext contexto)
    {
        var problema = contexto.ProblemDetails;
        if (problema.Detail is null
            && problema.Status is { } estado
            && Traducciones.TryGetValue(estado, out var traduccion)
            && problema.Title == traduccion.Ingles)
        {
            problema.Title = traduccion.Titulo;
            problema.Detail = traduccion.Detalle;
        }
    }
}
