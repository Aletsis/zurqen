using System.Net;
using System.Text;
using System.Text.Json;
using System.Xml.Linq;
using Zurqen.Facturacion.Aplicacion.Pac;
using Zurqen.Facturacion.Dominio.Pac;
using Zurqen.Facturacion.Infraestructura.Pac;

namespace Zurqen.Facturacion.Tests.Soporte;

/// <summary>
/// El servidor de SW Sapien, como dicen su documentación, su colección de Postman y las pruebas de su SDK (diciembre de 2026): entrar,
/// timbrar un XML sellado y consultar el saldo. Del real solo se ha comparado qué contesta a credenciales que no sirven.
/// </summary>
internal sealed class SwDeMentira : HttpMessageHandler, IHttpClientFactory
{
    public const string Contrasena = "contraseña";
    public const string Token = "aaa.bbb.ccc";

    private readonly Dictionary<string, string> timbrados = [];

    public sealed record Pedida(string Metodo, string Url, string? Tipo, string? Cuerpo, string? Acceso);

    public List<Pedida> Peticiones { get; } = [];

    public IEnumerable<string> Rutas => Peticiones.Select(p => $"{p.Metodo} {p.Url}");

    /// <summary>Cuántos CFDI distintos ha timbrado.</summary>
    public int Timbrados => timbrados.Count;

    /// <summary>Lo que contesta la consulta de saldo en "data".</summary>
    public object? Saldo { get; set; } = new { stampsBalance = 5, isUnlimited = false };

    /// <summary>Contesta en lugar del servidor si no regresa null. Recibe la ruta sin el servidor.</summary>
    public Func<string, HttpResponseMessage?> EnLugar { get; set; } = _ => null;

    /// <summary>Timbra, pero su primera respuesta no llega.</summary>
    public bool PierdeLaRespuesta { get; set; }

    public HttpClient CreateClient(string name) => new(this, disposeHandler: false);

    public static HttpResponseMessage Contesta(HttpStatusCode codigo, string cuerpo = "") =>
        new(codigo) { Content = new StringContent(cuerpo, Encoding.UTF8, "application/json") };

    public static HttpResponseMessage Error(string? mensaje, string? detalle = null, object? datos = null,
        HttpStatusCode codigo = HttpStatusCode.BadRequest) =>
        Contesta(
            codigo,
            JsonSerializer.Serialize(new { message = mensaje, messageDetail = detalle, data = datos, status = "error" }));

    private static HttpResponseMessage Exito(object? datos) =>
        Contesta(HttpStatusCode.OK, JsonSerializer.Serialize(new { data = datos, status = "success" }));

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage p, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        Peticiones.Add(new Pedida(
            p.Method.Method,
            p.RequestUri!.AbsoluteUri,
            p.Content?.Headers.ContentType?.MediaType,
            p.Content is null ? null : await p.Content.ReadAsStringAsync(ct),
            p.Headers.Authorization?.ToString()));
        var ruta = p.RequestUri.AbsolutePath;
        if (EnLugar(ruta) is { } otra)
        {
            return otra;
        }

        if (ruta == "/v2/security/authenticate")
        {
            var datos = JsonDocument.Parse(Peticiones[^1].Cuerpo!).RootElement;
            return datos.GetProperty("user").GetString() == "ana" && datos.GetProperty("password").GetString() == Contrasena
                ? Exito(new { token = Token, expires_in = 1630012447, tokeny_type = "Bearer" })
                : Error("AU2000 - El usuario y/o contraseña son inválidos, no se puede autenticar el servicio.");
        }

        if (Peticiones[^1].Acceso != $"Bearer {Token}")
        {
            return Error("AU4000 - No fue posible validar el token.", codigo: HttpStatusCode.Unauthorized);
        }

        return ruta switch
        {
            "/management/v2/api/users/balance" => Exito(Saldo),
            "/cfdi33/stamp/v4" => await TimbrarAsync(((MultipartFormDataContent)p.Content!).Single()),
            _ => Contesta(HttpStatusCode.NotFound),
        };
    }

    private async Task<HttpResponseMessage> TimbrarAsync(HttpContent parte)
    {
        if (parte.Headers.ContentDisposition is not { Name: "xml", FileName: "xml" })
        {
            return Error("301 - La estructura del comprobante es incorrecta.");
        }

        var xml = await parte.ReadAsByteArrayAsync();
        var sello = XDocument.Parse(Encoding.UTF8.GetString(xml)).Root!.Attribute("Sello")!.Value;
        if (timbrados.TryGetValue(sello, out var anterior))
        {
            return Error("307. El comprobante contiene un timbre previo.", datos: new { cfdi = anterior });
        }

        var timbrado = (RespuestaDelPac.Timbrado)await new PacSimulado(new RelojFijo(Crear.Ahora)).TimbrarAsync(
            new CfdiParaElPac(xml, null), new AccesoAlPac(AmbienteDelPac.Pruebas, FormaDeAcceso.Token, null, "x"), default);
        timbrados[sello] = Encoding.UTF8.GetString(timbrado.Xml);
        return PierdeLaRespuesta ? throw new HttpRequestException("Se cortó.") : Exito(new { cfdi = timbrados[sello] });
    }
}
