using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Microsoft.Extensions.DependencyInjection;
using Zurqen.Facturacion.Aplicacion.Pac;
using Zurqen.Facturacion.Dominio.Cfdi;
using Zurqen.Facturacion.Dominio.Pac;

namespace Zurqen.Facturacion.Infraestructura.Pac.Facturama;

/// <summary>
/// Facturama, con su "API Web" (S3, PR 4c): recibe los datos en JSON y sella con el CSD que la empresa subió en su portal.
/// A una factura con el mismo folio y fecha contesta 208 con la que ya tenía, pero eso no está en su documentación, así que no se
/// depende de ello: antes de mandarla se busca, y si no se puede confirmar que no está, no se manda (RF-FAC-04).
/// </summary>
public sealed partial class PacFacturama(IHttpClientFactory clientes) : IProveedorQueSella
{
    public const string ClaveDelPac = "Facturama";

    /// <summary>El de <see cref="IHttpClientFactory"/>.</summary>
    internal const string Cliente = "facturama";

    internal const string SinConexion = "Facturama no contestó.";

    /// <summary>Las que se leen al buscar, de 10 facturas. Con el folio como filtro sobra una.</summary>
    internal const int PaginasMaximas = 20;

    /// <summary>Las 72 horas del SAT y un día más, por los husos.</summary>
    internal static TimeSpan DiasDeDuda => TimeSpan.FromDays(4);

    public string Clave => ClaveDelPac;

    public string Nombre => "Facturama";

    public IReadOnlyList<AmbienteDelPac> Ambientes => [AmbienteDelPac.Pruebas, AmbienteDelPac.Produccion];

    public IReadOnlyList<FormaDeAcceso> FormasDeAcceso => [FormaDeAcceso.UsuarioYContrasena];

    public byte[] Solicitud(XDocument cfdi) => SolicitudDeFacturama.Generar(cfdi);

    public Task<RespuestaDelPac> TimbrarAsync(CfdiParaElPac cfdi, AccesoAlPac acceso, CancellationToken ct) =>
        ConRedAsync(
            async () =>
            {
                var factura = FacturaBuscada.De(cfdi.Xml);
                if (await ProblemaDeLaCuentaAsync(acceso, factura.Emisor, ct) is { } problema)
                {
                    return problema;
                }

                if (await BuscarFacturaAsync(factura, acceso, ct) is not RespuestaDelPac.NoEncontrado and var anterior)
                {
                    return anterior;
                }

                if (await PrepararSerieAsync(factura, acceso, ct) is { } sinSerie)
                {
                    return sinSerie;
                }

                using var respuesta = await PedirAsync(acceso, HttpMethod.Post, "3/cfdis", ct, cfdi.Solicitud!);
                var cuerpo = await respuesta.Content.ReadAsStringAsync(ct);
                return respuesta.StatusCode switch
                {
                    HttpStatusCode.OK or HttpStatusCode.Created or HttpStatusCode.AlreadyReported => await DescargarAsync(Texto(Leer(cuerpo), "Id"), acceso, ct),
                    HttpStatusCode.BadRequest => await RechazadaAsync(factura, cuerpo, acceso, ct),
                    var codigo => Inesperada(codigo),
                };
            },
            motivo => new RespuestaDelPac.SinRespuesta(motivo),
            ct);

    public Task<RespuestaDelPac> BuscarAsync(CfdiParaElPac cfdi, AccesoAlPac acceso, CancellationToken ct) =>
        ConRedAsync(
            async () =>
            {
                var factura = FacturaBuscada.De(cfdi.Xml);
                // En la cuenta de otra empresa no aparecería, y eso no quiere decir que no esté timbrada.
                return await ProblemaDeLaCuentaAsync(acceso, factura.Emisor, ct)
                    ?? await BuscarFacturaAsync(factura, acceso, ct) switch
                    {
                        // Su folio lo tiene otra: la nuestra no se timbró.
                        RespuestaDelPac.Rechazado => new RespuestaDelPac.NoEncontrado(),
                        var otra => otra,
                    };
            },
            motivo => new RespuestaDelPac.SinRespuesta(motivo),
            ct);

    public Task<string?> ProbarAsync(AccesoAlPac acceso, EmisorDeFactura emisor, CancellationToken ct) =>
        ConRedAsync<string?>(
            async () => await ProblemaDeLaCuentaAsync(acceso, emisor, ct) switch
            {
                RespuestaDelPac.CuentaConProblema p => p.Motivo,
                RespuestaDelPac.SinRespuesta s => s.Motivo,
                _ => null,
            },
            motivo => motivo,
            ct);

    /// <summary>Facturama timbra con los datos de la cuenta, no con los que se le manden: tienen que ser los de la empresa.</summary>
    private async Task<RespuestaDelPac?> ProblemaDeLaCuentaAsync(AccesoAlPac acceso, EmisorDeFactura emisor, CancellationToken ct)
    {
        using var respuesta = await PedirAsync(acceso, HttpMethod.Get, "taxentity", ct);
        if (respuesta.StatusCode != HttpStatusCode.OK)
        {
            return Inesperada(respuesta.StatusCode);
        }

        var perfil = Leer(await respuesta.Content.ReadAsStringAsync(ct));
        var (rfc, regimen) = (Texto(perfil, "Rfc"), Texto(perfil, "FiscalRegime"));
        return (rfc, regimen) switch
        {
            ("", _) => new RespuestaDelPac.CuentaConProblema(
                "La cuenta de Facturama no tiene RFC. Completa ahí el perfil fiscal y sube el CSD de la empresa."),
            _ when !Iguales(rfc, emisor.Rfc.Valor) => new RespuestaDelPac.CuentaConProblema(
                $"La cuenta de Facturama es del RFC {rfc} y la empresa es {emisor.Rfc.Valor}. Usa la cuenta de la empresa."),
            // Puede venir con su descripción.
            _ when !regimen.StartsWith(emisor.RegimenFiscal, StringComparison.Ordinal) => new RespuestaDelPac.CuentaConProblema(
                $"El régimen fiscal en Facturama no es {emisor.RegimenFiscal}, el de la empresa. Corrígelo en su portal."),
            _ => null,
        };
    }

    /// <summary>
    /// Facturama solo acepta series dadas de alta en una de sus sucursales, que reconoce por su código postal. Si a la sucursal le
    /// falta la serie, se agrega; la sucursal la agrega la persona, porque lleva su dirección.
    /// </summary>
    /// <returns>Por qué no se puede timbrar, o null.</returns>
    private async Task<RespuestaDelPac?> PrepararSerieAsync(FacturaBuscada factura, AccesoAlPac acceso, CancellationToken ct)
    {
        using var sucursales = await PedirAsync(acceso, HttpMethod.Get, "api/BranchOffice", ct);
        if (sucursales.StatusCode != HttpStatusCode.OK)
        {
            return Inesperada(sucursales.StatusCode);
        }

        var ids = Lista(await sucursales.Content.ReadAsStringAsync(ct))
            .Where(s => s.TryGetProperty("Address", out var direccion) && Texto(direccion, "ZipCode") == factura.LugarDeExpedicion)
            .Select(s => Texto(s, "Id"))
            .ToList();
        if (ids.Count == 0)
        {
            return new RespuestaDelPac.Rechazado(
                "Lugar de expedición",
                $"Facturama no tiene un lugar de expedición con el código postal {factura.LugarDeExpedicion}. "
                + "Agrégalo en el perfil fiscal de su portal y timbra otra vez.");
        }

        foreach (var id in ids)
        {
            using var series = await PedirAsync(acceso, HttpMethod.Get, $"api/serie/{Uri.EscapeDataString(id)}", ct);
            if (series.StatusCode != HttpStatusCode.OK)
            {
                return Inesperada(series.StatusCode);
            }

            if (Lista(await series.Content.ReadAsStringAsync(ct)).Any(s => Iguales(Texto(s, "Name"), factura.Serie)))
            {
                return null;
            }
        }

        var serie = JsonSerializer.SerializeToUtf8Bytes(new
        {
            IdBranchOffice = ids[0],
            Name = factura.Serie,
            Description = "ZURQEN",
            Folio = int.Parse(factura.Folio, CultureInfo.InvariantCulture),
        });
        using var alta = await PedirAsync(acceso, HttpMethod.Post, $"api/serie/{Uri.EscapeDataString(ids[0])}", ct, serie);
        // Un 400 es que otra factura la acaba de agregar o que no la acepta: Facturama lo dirá al mandar la factura.
        return alta.StatusCode is HttpStatusCode.OK or HttpStatusCode.Created or HttpStatusCode.BadRequest
            ? null
            : Inesperada(alta.StatusCode);
    }

    /// <summary>
    /// Un 400 casi siempre es un dato mal, pero también podría ser que ya la tenía. Rechazada quiere decir que no está timbrada, así
    /// que antes de decirlo se comprueba.
    /// </summary>
    private async Task<RespuestaDelPac> RechazadaAsync(
        FacturaBuscada factura, string cuerpo, AccesoAlPac acceso, CancellationToken ct)
    {
        if (await BuscarFacturaAsync(factura, acceso, ct) is not RespuestaDelPac.NoEncontrado and var anterior)
        {
            return anterior;
        }

        var motivo = Motivo(cuerpo);
        return EsDeLaSuscripcion().IsMatch(motivo)
            ? new RespuestaDelPac.CuentaConProblema($"Facturama: {motivo}")
            : new RespuestaDelPac.Rechazado("Facturama", motivo);
    }

    /// <returns>
    /// <c>Timbrado</c>, <c>NoEncontrado</c>, <c>Rechazado</c> si el folio lo tiene otra factura, o <c>SinRespuesta</c> si no se puede
    /// confirmar.
    /// </returns>
    private async Task<RespuestaDelPac> BuscarFacturaAsync(FacturaBuscada factura, AccesoAlPac acceso, CancellationToken ct)
    {
        var conSuFolio = new List<JsonElement>();
        for (var pagina = 0; ; pagina++)
        {
            if (pagina == PaginasMaximas)
            {
                return new RespuestaDelPac.SinRespuesta("Facturama regresó demasiadas facturas al buscar el folio.");
            }

            using var respuesta = await PedirAsync(
                acceso,
                HttpMethod.Get,
                $"cfdi?type=issued&status=all&serie={Uri.EscapeDataString(factura.Serie)}"
                + $"&folioStart={factura.Folio}&folioEnd={factura.Folio}&page={pagina}",
                ct);
            if (respuesta.StatusCode != HttpStatusCode.OK)
            {
                return Inesperada(respuesta.StatusCode);
            }

            var lista = Leer(await respuesta.Content.ReadAsStringAsync(ct));
            if (lista.ValueKind != JsonValueKind.Array)
            {
                return Inesperada(respuesta.StatusCode);
            }

            if (lista.GetArrayLength() == 0)
            {
                break;
            }

            // No se confía solo en su filtro: otra serie u otro folio no cuentan. Lo que marca inválido no se timbró.
            conSuFolio.AddRange(lista.EnumerateArray().Where(f =>
                Iguales(Texto(f, "Serie"), factura.Serie)
                && Iguales(Texto(f, "Folio"), factura.Folio)
                && !Iguales(Texto(f, "Status"), "invalid")));
        }

        if (conSuFolio.Count == 0)
        {
            return new RespuestaDelPac.NoEncontrado();
        }

        var posibles = conSuFolio.Where(f => !factura.EsOtra(f)).ToList();
        if (posibles.FirstOrDefault(factura.Es) is { ValueKind: JsonValueKind.Object } nuestra)
        {
            return Texto(nuestra, "Uuid").Length == 0
                ? new RespuestaDelPac.SinRespuesta("Facturama tiene la factura, pero todavía no dice si la timbró.")
                : await DescargarAsync(Texto(nuestra, "Id"), acceso, ct);
        }

        return posibles.Count == 0
            ? new RespuestaDelPac.Rechazado(
                "Folio repetido",
                $"En Facturama ya hay otra factura con el folio {factura.Serie}{factura.Folio}. "
                + "Descarta esta y hazla otra vez con una serie que no se use ahí.")
            : new RespuestaDelPac.SinRespuesta(
                $"En Facturama hay una factura con el folio {factura.Serie}{factura.Folio} que se parece a esta, pero no es igual. "
                + "Revísala en su portal.");
    }

    private async Task<RespuestaDelPac> DescargarAsync(string id, AccesoAlPac acceso, CancellationToken ct)
    {
        using var respuesta = await PedirAsync(acceso, HttpMethod.Get, $"cfdi/xml/issued/{Uri.EscapeDataString(id)}", ct);
        // Ya está timbrada: ni un 401 aquí es "no se timbró". El siguiente intento la busca y la vuelve a bajar.
        return respuesta.StatusCode == HttpStatusCode.OK
            ? new RespuestaDelPac.Timbrado(
                Convert.FromBase64String(Texto(Leer(await respuesta.Content.ReadAsStringAsync(ct)), "Content")))
            : new RespuestaDelPac.SinRespuesta("Facturama timbró la factura, pero no entregó su XML.");
    }

    private Task<HttpResponseMessage> PedirAsync(
        AccesoAlPac acceso, HttpMethod metodo, string ruta, CancellationToken ct, byte[]? json = null)
    {
        var servidor = acceso.Ambiente == AmbienteDelPac.Produccion
            ? "https://api.facturama.mx/"
            : "https://apisandbox.facturama.mx/";
        var peticion = new HttpRequestMessage(metodo, servidor + ruta);
        peticion.Headers.Authorization = new AuthenticationHeaderValue(
            "Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes($"{acceso.Usuario}:{acceso.Secreto}")));
        if (json is not null)
        {
            peticion.Content = new ByteArrayContent(json);
            peticion.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
        }

        return clientes.CreateClient(Cliente).SendAsync(peticion, ct);
    }

    /// <summary>Una falla de red o una respuesta que no se puede leer no dice si se timbró.</summary>
    private static async Task<T> ConRedAsync<T>(Func<Task<T>> hacer, Func<string, T> sinRespuesta, CancellationToken ct)
    {
        try
        {
            return await hacer();
        }
        catch (Exception e) when (
            e is HttpRequestException or JsonException or FormatException or OperationCanceledException
            && !ct.IsCancellationRequested)
        {
            return sinRespuesta(SinConexion);
        }
    }

    private static RespuestaDelPac Inesperada(HttpStatusCode codigo) => codigo switch
    {
        HttpStatusCode.Unauthorized => new RespuestaDelPac.CuentaConProblema(
            "Facturama no reconoce el usuario o la contraseña, o la suscripción no está activa."),
        HttpStatusCode.PaymentRequired or HttpStatusCode.Forbidden => new RespuestaDelPac.CuentaConProblema(
            "Facturama no le permite timbrar a la cuenta. Revisa la suscripción en su portal."),
        _ => new RespuestaDelPac.SinRespuesta($"Facturama contestó algo que no se esperaba (HTTP {(int)codigo})."),
    };

    /// <summary>{ "Message": "…", "ModelState": { "campo": ["…"] } }. Lo que dice cada campo es lo que sirve para corregir.</summary>
    private static string Motivo(string cuerpo)
    {
        var error = Leer(cuerpo);
        var detalles = error.ValueKind == JsonValueKind.Object
            && error.TryGetProperty("ModelState", out var campos)
            && campos.ValueKind == JsonValueKind.Object
                ? campos.EnumerateObject()
                    .Where(c => c.Value.ValueKind == JsonValueKind.Array)
                    .SelectMany(c => c.Value.EnumerateArray().Select(m => m.ToString()))
                    .Where(m => !string.IsNullOrWhiteSpace(m))
                    .Distinct()
                    .ToList()
                : [];
        return (detalles, Texto(error, "Message")) switch
        {
            ({ Count: > 0 }, _) => string.Join(' ', detalles),
            (_, { Length: > 0 } mensaje) => mensaje,
            _ => "Facturama no aceptó la factura y no dijo por qué.",
        };
    }

    [GeneratedRegex(@"suscripci[oó]n|\b(folios|timbres)\b.*\b(disponibles|suficientes|agota\w*)", RegexOptions.IgnoreCase)]
    private static partial Regex EsDeLaSuscripcion();

    private static JsonElement Leer(string json)
    {
        using var documento = JsonDocument.Parse(json);
        return documento.RootElement.Clone();
    }

    private static IEnumerable<JsonElement> Lista(string json) =>
        Leer(json) is { ValueKind: JsonValueKind.Array } lista ? lista.EnumerateArray() : throw new JsonException("No es una lista.");

    private static string Texto(JsonElement de, string campo) =>
        de.ValueKind == JsonValueKind.Object && de.TryGetProperty(campo, out var valor) && valor.ValueKind != JsonValueKind.Null
            ? valor.ToString().Trim()
            : string.Empty;

    private static bool Iguales(string uno, string otro) => string.Equals(uno, otro, StringComparison.OrdinalIgnoreCase);

    /// <summary>Con qué se reconoce la factura en su listado.</summary>
    private sealed record FacturaBuscada(
        EmisorDeFactura Emisor, string LugarDeExpedicion, string Serie, string Folio, string Receptor, string Fecha, decimal Total)
    {
        public static FacturaBuscada De(byte[] xml)
        {
            using var flujo = new MemoryStream(xml);
            var cfdi = XDocument.Load(flujo).Root!;
            XNamespace espacio = XmlDelCfdi.EspacioDeNombres;
            var emisor = cfdi.Element(espacio + "Emisor")!;
            string Dato(XElement de, string nombre) => de.Attribute(nombre)!.Value;
            return new FacturaBuscada(
                new EmisorDeFactura(
                    Zurqen.Compartido.Dominio.Rfc.Crear(Dato(emisor, "Rfc")).Valor, Dato(emisor, "Nombre"), Dato(emisor, "RegimenFiscal")),
                Dato(cfdi, "LugarExpedicion"),
                Dato(cfdi, "Serie"),
                Dato(cfdi, "Folio"),
                Dato(cfdi.Element(espacio + "Receptor")!, "Rfc"),
                Dato(cfdi, "Fecha"),
                decimal.Parse(Dato(cfdi, "Total"), CultureInfo.InvariantCulture));
        }

        public bool Es(JsonElement otra) =>
            Iguales(Texto(otra, "Rfc"), Receptor)
            && decimal.TryParse(Texto(otra, "Total"), NumberStyles.Number, CultureInfo.InvariantCulture, out var total)
            && total == Total;

        /// <summary>
        /// Con seguridad: ni el cliente ni la fecha son los de esta, o la fecha es de otros días. Esta solo pudo timbrarse en las 72
        /// horas siguientes a la suya, aunque Facturama la hubiera cambiado por la del timbrado o por la de otro huso.
        /// </summary>
        public bool EsOtra(JsonElement otra) =>
            // Sin su huso, que puede venir o no: se compara la hora local.
            DateTime.TryParse(
                string.Concat(Texto(otra, "Date").Take(Fecha.Length)), CultureInfo.InvariantCulture, DateTimeStyles.None, out var fecha)
            && ((fecha - DateTime.Parse(Fecha, CultureInfo.InvariantCulture)).Duration() > DiasDeDuda
                || (fecha.ToString("s", CultureInfo.InvariantCulture) != Fecha
                    && Texto(otra, "Rfc") is { Length: > 0 } rfc
                    && !Iguales(rfc, Receptor)));
    }
}

internal static class RegistroDeFacturama
{
    public static void AgregarFacturama(this IServiceCollection servicios)
    {
        servicios.AddHttpClient(PacFacturama.Cliente, c =>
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
        servicios.AddSingleton<IProveedorTimbrado, PacFacturama>();
    }
}
