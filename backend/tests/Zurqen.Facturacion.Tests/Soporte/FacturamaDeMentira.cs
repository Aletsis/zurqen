using System.Net;
using System.Text;
using System.Text.Json;
using System.Xml.Linq;
using Zurqen.Facturacion.Aplicacion.Pac;
using Zurqen.Facturacion.Dominio.Cfdi;

namespace Zurqen.Facturacion.Tests.Soporte;

/// <summary>
/// El servidor de Facturama, como contesta su ambiente de pruebas (diciembre de 2026): perfil fiscal, sucursales, series, alta, listado
/// y descarga del XML. Guarda lo que timbra.
/// </summary>
internal sealed class FacturamaDeMentira : HttpMessageHandler, IHttpClientFactory
{
    public sealed record Pedida(string Metodo, string Url, string? Cuerpo, string? Acceso);

    public List<Pedida> Peticiones { get; } = [];

    public IEnumerable<string> Rutas => Peticiones.Select(p => $"{p.Metodo} {new Uri(p.Url).AbsolutePath}");

    /// <summary>Lo que hay en la cuenta, como sale en el listado.</summary>
    public List<Dictionary<string, object?>> Facturas { get; } = [];

    public Dictionary<string, byte[]> Xmls { get; } = [];

    public object Perfil { get; set; } = new { Rfc = "ABC010101AB1", FiscalRegime = "601", TaxName = "ABC" };

    /// <summary>Código postal y series de cada sucursal.</summary>
    public List<(string Cp, List<string> Series)> Sucursales { get; } = [("99999", ["F"]), ("22000", ["F"])];

    /// <summary>Contesta en lugar del servidor si no regresa null. Recibe "GET /cfdi" y cuántas veces se ha pedido.</summary>
    public Func<string, int, HttpResponseMessage?> EnLugar { get; set; } = (_, _) => null;

    /// <summary>Timbra, pero su respuesta no llega.</summary>
    public bool PierdeLaRespuesta { get; set; }

    /// <summary>Cambia el CFDI antes de sellarlo.</summary>
    public Action<XElement> AlSellar { get; set; } = _ => { };

    /// <summary>El CFDI que Facturama armaría con la última solicitud.</summary>
    public CfdiParaElPac? Esperado { get; set; }

    public HttpClient CreateClient(string name) => new(this, disposeHandler: false);

    public static HttpResponseMessage Contesta(HttpStatusCode codigo, string cuerpo = "") =>
        new(codigo) { Content = new StringContent(cuerpo, Encoding.UTF8, "application/json") };

    private static HttpResponseMessage Json(object valor) => Contesta(HttpStatusCode.OK, JsonSerializer.Serialize(valor));

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage p, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var ruta = $"{p.Method} {p.RequestUri!.AbsolutePath}";
        Peticiones.Add(new Pedida(
            p.Method.Method,
            p.RequestUri.AbsoluteUri,
            p.Content is null ? null : await p.Content.ReadAsStringAsync(ct),
            p.Headers.Authorization?.ToString()));
        if (EnLugar(ruta, Rutas.Count(r => r == ruta)) is { } otra)
        {
            return otra;
        }

        return ruta switch
        {
            "GET /taxentity" => Json(Perfil),
            "GET /cfdi" => Json(Facturas.Skip(10 * int.Parse(p.RequestUri.Query.Split("page=")[1])).Take(10)),
            "GET /api/BranchOffice" => Json(Sucursales.Select((s, i) => new { Id = $"s{i}", Address = new { ZipCode = s.Cp } })),
            _ when ruta.StartsWith("GET /api/serie/s", StringComparison.Ordinal) =>
                Json(Sucursales[ruta[^1] - '0'].Series.Select(s => new { Folio = 0, Name = s })),
            _ when ruta.StartsWith("POST /api/serie/s", StringComparison.Ordinal) =>
                AgregarSerie(Sucursales[ruta[^1] - '0'].Series, JsonDocument.Parse(Peticiones[^1].Cuerpo!).RootElement),
            "POST /3/cfdis" => Timbrar(JsonDocument.Parse(Peticiones[^1].Cuerpo!).RootElement),
            _ when Xmls.TryGetValue(p.RequestUri.AbsolutePath.Replace("/cfdi/xml/issued/", ""), out var xml) =>
                Json(new { ContentEncoding = "base64", ContentType = "xml", Content = Convert.ToBase64String(xml) }),
            _ => Contesta(HttpStatusCode.NotFound),
        };
    }

    private static HttpResponseMessage AgregarSerie(List<string> series, JsonElement serie)
    {
        series.Add(serie.GetProperty("Name").GetString()!);
        return Contesta(HttpStatusCode.Created, serie.ToString());
    }

    private HttpResponseMessage Timbrar(JsonElement solicitud)
    {
        if (!Sucursales.Any(s => s.Cp == solicitud.GetProperty("ExpeditionPlace").GetString()
            && s.Series.Contains(solicitud.GetProperty("Serie").GetString()!)))
        {
            return Contesta(HttpStatusCode.BadRequest, """{"Message":"El atributo 'Serie' debe existir en la sucursal"}""");
        }

        var id = $"id-{Xmls.Count + 1}";
        Guardar(id, Esperado!.Xml);
        Facturas.Add(new()
        {
            ["Id"] = id,
            ["Serie"] = solicitud.GetProperty("Serie").GetString(),
            ["Folio"] = solicitud.GetProperty("Folio").GetString(),
            ["Rfc"] = solicitud.GetProperty("Receiver").GetProperty("Rfc").GetString(),
            ["Date"] = solicitud.GetProperty("Date").GetString(),
            ["Total"] = solicitud.GetProperty("Items").EnumerateArray().Sum(i => i.GetProperty("Total").GetDecimal()),
            ["Uuid"] = "0f0e0d0c-0b0a-0908-0706-050403020100",
            ["Status"] = "active",
        });
        return PierdeLaRespuesta ? throw new HttpRequestException("Se cortó.") : Contesta(HttpStatusCode.Created, $$"""{"Id":"{{id}}"}""");
    }

    private void Guardar(string id, byte[] sinSello)
    {
        var cfdi = XDocument.Parse(Encoding.UTF8.GetString(sinSello));
        cfdi.Root!.SetAttributeValue("Sello", "RkFD");
        AlSellar(cfdi.Root);
        XNamespace tfd = TimbreFiscal.EspacioDeNombres;
        cfdi.Root.Add(new XElement(
            XNamespace.Get(XmlDelCfdi.EspacioDeNombres) + "Complemento",
            new XElement(
                tfd + "TimbreFiscalDigital",
                new XAttribute("UUID", "0F0E0D0C-0B0A-0908-0706-050403020100"),
                new XAttribute("FechaTimbrado", "2027-01-05T10:11:12"),
                new XAttribute("RfcProvCertif", "SPR190613I52"),
                new XAttribute("SelloCFD", "RkFD"),
                new XAttribute("NoCertificadoSAT", "30001000000500003456"),
                new XAttribute("SelloSAT", "QkI="))));
        Xmls[id] = Encoding.UTF8.GetBytes(cfdi.ToString());
    }
}
