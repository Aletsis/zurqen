using System.Reflection;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Zurqen.Compartido.Endpoints;

/// <summary>
/// Pone en español los ProblemDetails que escribe ASP.NET Core por su cuenta: una ruta que no existe (404), un método
/// que la ruta no acepta (405), un cuerpo que no es JSON válido o con un campo del tipo equivocado (400), un tipo de
/// contenido no admitido (415), un cuerpo demasiado grande (413) y un error inesperado (500). Solo cambia los que traen el título en inglés del framework
/// y sin detalle; los que arma <see cref="ResultadoHttp"/> (por ejemplo, un 404 de un registro de otra empresa o un
/// 400 de validación) conservan su título y su detalle. Un parámetro de ruta o de consulta con un valor que no es de su
/// tipo dice cuál es y, si es un enum, qué valores acepta.
/// </summary>
public static partial class ProblemasEnEspanol
{
    public const string PeticionMalFormada =
        "La petición no tiene el formato esperado: revisa que el cuerpo sea JSON válido y que cada campo tenga el tipo correcto.";

    public const string RutaInexistente = "La dirección que pediste no existe.";

    public const string MetodoNoPermitido = "La dirección existe, pero no acepta este método.";

    public const string TipoNoAdmitido = "Envía el cuerpo como application/json o, si es un archivo, como multipart/form-data.";

    public const string PeticionDemasiadoGrande = "Lo que enviaste pesa más de lo que esta dirección acepta.";

    public const string ErrorInesperado = "Ocurrió un error inesperado. Intenta de nuevo; si sigue pasando, avisa a soporte.";

    /// <summary>Por código: el título en inglés que pone el framework, y el título y el detalle en español.</summary>
    private static Dictionary<int, (string Ingles, string Titulo, string Detalle)> Traducciones => new()
    {
        [StatusCodes.Status400BadRequest] = ("Bad Request", "Petición mal formada", PeticionMalFormada),
        [StatusCodes.Status404NotFound] = ("Not Found", "No encontrado", RutaInexistente),
        [StatusCodes.Status405MethodNotAllowed] = ("Method Not Allowed", "Método no permitido", MetodoNoPermitido),
        [StatusCodes.Status413PayloadTooLarge] =
            ("Content Too Large", "Petición demasiado grande", PeticionDemasiadoGrande),
        [StatusCodes.Status415UnsupportedMediaType] =
            ("Unsupported Media Type", "Tipo de contenido no admitido", TipoNoAdmitido),
        [StatusCodes.Status500InternalServerError] =
            ("An error occurred while processing your request.", "Error del servidor", ErrorInesperado),
    };

    /// <summary>
    /// Registra ProblemDetails con la traducción; la API lo usa en lugar de <c>AddProblemDetails()</c>. Los endpoints
    /// lanzan <see cref="BadHttpRequestException"/> en todo entorno (fuera de Development solo responderían 400 sin
    /// decir por qué), y el manejador de excepciones de la API la convierte en el 400 que explica el parámetro.
    /// </summary>
    public static IServiceCollection AgregarProblemasEnEspanol(this IServiceCollection servicios) =>
        servicios
            .Configure<RouteHandlerOptions>(o => o.ThrowOnBadRequest = true)
            .AddProblemDetails(o => o.CustomizeProblemDetails = Traducir);

    public static void Traducir(ProblemDetailsContext contexto)
    {
        var problema = contexto.ProblemDetails;
        if (contexto.Exception is BadHttpRequestException malFormada
            && ParametroInvalido().Match(malFormada.Message) is { Success: true } invalido)
        {
            var nombre = invalido.Groups["nombre"].Value;
            var mensaje = MensajeDeParametro(contexto.HttpContext, nombre, invalido.Groups["valor"].Value);
            problema.Title = "Petición mal formada";
            problema.Detail = mensaje;
            problema.Extensions["errors"] = new Dictionary<string, string[]> { [nombre] = [mensaje] };
            return;
        }

        if (problema.Detail is null
            && problema.Status is { } estado
            && Traducciones.TryGetValue(estado, out var traduccion)
            && problema.Title == traduccion.Ingles)
        {
            problema.Title = traduccion.Titulo;
            problema.Detail = traduccion.Detalle;
        }
    }

    /// <summary>
    /// "El catálogo no existe" o "limite no es un número" sin adivinar: el valor, el parámetro y, si es un enum, sus
    /// valores, que se leen de la firma del endpoint.
    /// </summary>
    internal static string MensajeDeParametro(HttpContext contexto, string nombre, string valor)
    {
        var mensaje = $"\"{valor}\" no es un valor válido para {nombre}.";
        // El manejador de excepciones quita el endpoint de la petición; la excepción lo conserva.
        var endpoint = contexto.Features.Get<IExceptionHandlerFeature>()?.Endpoint ?? contexto.GetEndpoint();
        var tipo = endpoint?.Metadata.GetMetadata<MethodInfo>()?.GetParameters()
            .FirstOrDefault(p => p.Name == nombre)?.ParameterType;
        tipo = tipo is null ? null : Nullable.GetUnderlyingType(tipo) ?? tipo;
        return tipo is { IsEnum: true }
            ? $"{mensaje} Usa uno de estos: {string.Join(", ", Enum.GetNames(tipo))}."
            : mensaje;
    }

    /// <summary>El mensaje de ASP.NET Core cuando no puede convertir un parámetro de ruta o de consulta a su tipo.</summary>
    [GeneratedRegex("""^Failed to bind parameter "\S+ (?<nombre>\w+)" from "(?<valor>.*)"\.$""")]
    private static partial Regex ParametroInvalido();
}
