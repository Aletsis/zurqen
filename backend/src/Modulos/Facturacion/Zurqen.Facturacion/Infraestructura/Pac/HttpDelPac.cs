using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;

namespace Zurqen.Facturacion.Infraestructura.Pac;

/// <summary>Lo que comparten los PAC que se usan por HTTP con JSON.</summary>
internal static class HttpDelPac
{
    /// <param name="nombre">El de <see cref="IHttpClientFactory"/>.</param>
    public static void AgregarClienteDelPac(this IServiceCollection servicios, string nombre) =>
        servicios.AddHttpClient(nombre, c =>
            {
                // Cada petición; el timbrado completo tiene su propio límite.
                c.Timeout = TimeSpan.FromSeconds(30);
                c.MaxResponseContentBufferSize = 5 * 1024 * 1024;
                c.DefaultRequestHeaders.UserAgent.ParseAdd("ZURQEN/1.0");
            })
            // Con las credenciales no se sigue a otro servidor.
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AllowAutoRedirect = false, UseCookies = false })
            // RNF-SEG-03: ni las direcciones ni los encabezados van a los registros.
            .RemoveAllLoggers();

    /// <summary>Una falla de red o una respuesta que no se puede leer no dice si se timbró.</summary>
    public static async Task<T> ConRedAsync<T>(Func<Task<T>> hacer, Func<T> sinRespuesta, CancellationToken ct)
    {
        try
        {
            return await hacer();
        }
        catch (Exception e) when (
            e is HttpRequestException or JsonException or FormatException or OperationCanceledException
            && !ct.IsCancellationRequested)
        {
            return sinRespuesta();
        }
    }

    public static JsonElement Leer(string json)
    {
        using var documento = JsonDocument.Parse(json);
        return documento.RootElement.Clone();
    }

    /// <summary>Vacío si no viene o es null.</summary>
    public static string Texto(JsonElement de, string campo) =>
        de.ValueKind == JsonValueKind.Object && de.TryGetProperty(campo, out var valor) && valor.ValueKind != JsonValueKind.Null
            ? valor.ToString().Trim()
            : string.Empty;
}
