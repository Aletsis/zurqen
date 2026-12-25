using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Microsoft.Extensions.DependencyInjection;
using Zurqen.Facturacion.Aplicacion.Pac;
using Zurqen.Facturacion.Dominio.Cfdi;
using Zurqen.Facturacion.Dominio.Pac;
using static Zurqen.Facturacion.Infraestructura.Pac.HttpDelPac;

namespace Zurqen.Facturacion.Infraestructura.Pac.SwSapien;

/// <summary>
/// SW Sapien (S3, PR 4b): recibe el XML ya sellado. Al mismo XML contesta 307 con el CFDI que ya había timbrado, así que repetirlo
/// no genera otro (RF-FAC-04). Está hecho con su documentación y su SDK, sin una cuenta: hasta probarlo con una real solo se
/// ofrece su ambiente de pruebas.
/// </summary>
public sealed partial class PacSwSapien(IHttpClientFactory clientes, TimeProvider reloj) : IProveedorTimbrado
{
    public const string ClaveDelPac = "SwSapien";

    /// <summary>El de <see cref="IHttpClientFactory"/>.</summary>
    internal const string Cliente = "sw-sapien";

    internal const string SinConexion = "SW Sapien no contestó.";

    internal const string CredencialesMalas = "SW Sapien no reconoce las credenciales. Genera un token nuevo en su portal o revisa la contraseña.";

    internal const string SinConfirmar =
        "SW Sapien no pudo confirmar si timbró esta factura. Búscala en su portal o pregúntale a su soporte.";

    private const string Servicios = "https://services.test.sw.com.mx/";
    private const string Consultas = "https://api.test.sw.com.mx/";

    /// <summary>El SAT da 72 horas. Con menos que esto, una fecha fuera de rango no puede ser por vieja.</summary>
    private static TimeSpan SeguroEnPlazo => TimeSpan.FromHours(60);

    public string Clave => ClaveDelPac;

    public string Nombre => "SW Sapien";

    public IReadOnlyList<AmbienteDelPac> Ambientes => [AmbienteDelPac.Pruebas];

    public IReadOnlyList<FormaDeAcceso> FormasDeAcceso => [FormaDeAcceso.Token, FormaDeAcceso.UsuarioYContrasena];

    public Task<RespuestaDelPac> TimbrarAsync(CfdiParaElPac cfdi, AccesoAlPac acceso, CancellationToken ct) =>
        ConRedAsync(() => MandarAsync(cfdi.Xml, acceso, ct), () => new RespuestaDelPac.SinRespuesta(SinConexion), ct);

    /// <summary>
    /// SW solo busca por UUID, y sin su respuesta no se conoce. Se manda el mismo XML: si lo había timbrado, regresa ese timbre. Si no,
    /// ya no acepta la fecha, pero no se sabe si revisa antes la fecha o el timbre, así que nunca se da por no timbrada.
    /// </summary>
    public async Task<RespuestaDelPac> BuscarAsync(CfdiParaElPac cfdi, AccesoAlPac acceso, CancellationToken ct) =>
        await TimbrarAsync(cfdi, acceso, ct) is var respuesta && respuesta is RespuestaDelPac.Rechazado
            ? new RespuestaDelPac.SinRespuesta(SinConfirmar)
            : respuesta;

    public Task<string?> ProbarAsync(AccesoAlPac acceso, EmisorDeFactura emisor, CancellationToken ct) =>
        ConRedAsync<string?>(() => RevisarSaldoAsync(acceso, ct), () => SinConexion, ct);

    private async Task<RespuestaDelPac> MandarAsync(byte[] xml, AccesoAlPac acceso, CancellationToken ct)
    {
        var (token, problema) = await EntrarAsync(acceso, ct);
        if (problema is not null)
        {
            return problema;
        }

        using var archivo = new ByteArrayContent(xml);
        using var contenido = new MultipartFormDataContent { { archivo, "xml", "xml" } };
        using var respuesta = await PedirAsync(HttpMethod.Post, Servicios + "cfdi33/stamp/v4", token, contenido, ct);
        if (respuesta.StatusCode is not (HttpStatusCode.OK or HttpStatusCode.BadRequest))
        {
            return await InesperadaAsync(respuesta, ct);
        }

        var cuerpo = Leer(await respuesta.Content.ReadAsStringAsync(ct));
        var error = ErrorDeSw.De(cuerpo);
        if (Texto(cuerpo, "status") == "success" || error.Codigo == "307")
        {
            var timbrado = Texto(Datos(cuerpo), "cfdi");
            // Ya está timbrada aunque no venga: el siguiente intento la vuelve a pedir.
            return timbrado.Length > 0
                ? new RespuestaDelPac.Timbrado(Encoding.UTF8.GetBytes(timbrado))
                : new RespuestaDelPac.SinRespuesta("SW Sapien timbró la factura, pero no entregó su XML.");
        }

        return error switch
        {
            _ when DeLaCuenta(error) is { } motivo => new RespuestaDelPac.CuentaConProblema(motivo),
            { Codigo: "401" } when !EnPlazo(xml) => new RespuestaDelPac.SinRespuesta(SinConfirmar),
            _ when EsRechazo().IsMatch(error.Codigo) => new RespuestaDelPac.Rechazado(error.Codigo, error.ParaCorregir),
            _ => NoEntendida(error),
        };
    }

    /// <summary>El token sin vencimiento se usa tal cual; con usuario y contraseña se pide uno, que dura dos horas.</summary>
    private async Task<(string Token, RespuestaDelPac? Problema)> EntrarAsync(AccesoAlPac acceso, CancellationToken ct)
    {
        if (acceso.Forma == FormaDeAcceso.Token)
        {
            return (acceso.Secreto, null);
        }

        using var credenciales = JsonContent.Create(new { user = acceso.Usuario, password = acceso.Secreto });
        // El cuerpo va con su tamaño, no por partes.
        await credenciales.LoadIntoBufferAsync(ct);
        using var respuesta = await PedirAsync(HttpMethod.Post, Servicios + "v2/security/authenticate", null, credenciales, ct);
        if (respuesta.StatusCode is not (HttpStatusCode.OK or HttpStatusCode.BadRequest))
        {
            return (string.Empty, await InesperadaAsync(respuesta, ct));
        }

        var cuerpo = Leer(await respuesta.Content.ReadAsStringAsync(ct));
        if (Texto(Datos(cuerpo), "token") is { Length: > 0 } token)
        {
            return (token, null);
        }

        var error = ErrorDeSw.De(cuerpo);
        return (string.Empty, DeLaCuenta(error) is { } motivo ? new RespuestaDelPac.CuentaConProblema(motivo) : NoEntendida(error));
    }

    private async Task<string?> RevisarSaldoAsync(AccesoAlPac acceso, CancellationToken ct)
    {
        var (token, problema) = await EntrarAsync(acceso, ct);
        if (problema is not null)
        {
            return Motivo(problema);
        }

        using var respuesta = await PedirAsync(HttpMethod.Get, Consultas + "management/v2/api/users/balance", token, null, ct);
        if (respuesta.StatusCode != HttpStatusCode.OK)
        {
            return Motivo(await InesperadaAsync(respuesta, ct));
        }

        var saldo = Datos(Leer(await respuesta.Content.ReadAsStringAsync(ct)));
        return Texto(saldo, "isUnlimited") == bool.TrueString
            || decimal.Parse(Texto(saldo, "stampsBalance"), CultureInfo.InvariantCulture) > 0
                ? null
                : "La cuenta de SW Sapien no tiene timbres.";
    }

    private async Task<HttpResponseMessage> PedirAsync(
        HttpMethod metodo, string direccion, string? token, HttpContent? contenido, CancellationToken ct)
    {
        using var peticion = new HttpRequestMessage(metodo, direccion) { Content = contenido };
        if (token is not null)
        {
            peticion.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        return await clientes.CreateClient(Cliente).SendAsync(peticion, ct);
    }

    /// <summary>Lo que no traiga queda vacío para <see cref="Texto"/>.</summary>
    private static JsonElement Datos(JsonElement cuerpo) =>
        cuerpo.ValueKind == JsonValueKind.Object && cuerpo.TryGetProperty("data", out var datos) ? datos : default;

    private static string Motivo(RespuestaDelPac problema) => problema switch
    {
        RespuestaDelPac.CuentaConProblema p => p.Motivo,
        RespuestaDelPac.SinRespuesta s => s.Motivo,
        _ => throw new InvalidOperationException("No es un problema."),
    };

    /// <summary>Con 401, su servidor también dice por qué: "AU4000 - No fue posible validar el token.". A veces llega sin cuerpo.</summary>
    private static async Task<RespuestaDelPac> InesperadaAsync(HttpResponseMessage respuesta, CancellationToken ct)
    {
        if (respuesta.StatusCode != HttpStatusCode.Unauthorized)
        {
            return new RespuestaDelPac.SinRespuesta($"SW Sapien contestó algo que no se esperaba (HTTP {(int)respuesta.StatusCode}).");
        }

        var cuerpo = await respuesta.Content.ReadAsStringAsync(ct);
        return new RespuestaDelPac.CuentaConProblema(DeLaCuenta(ErrorDeSw.DeTexto(cuerpo)) ?? CredencialesMalas);
    }

    /// <summary>Lo que no está en su catálogo, o ahí es una falla suya, no dice si se timbró.</summary>
    private static RespuestaDelPac.SinRespuesta NoEntendida(ErrorDeSw error) =>
        new(error.Mensaje.Length == 0 ? "SW Sapien contestó algo que no se esperaba." : $"SW Sapien contestó: {error.Mensaje}");

    /// <returns>null si el problema no es de la cuenta.</returns>
    private static string? DeLaCuenta(ErrorDeSw error) => error.Codigo switch
    {
        "AU2000" or "AU4000" or "AU4101" or "S2102" => CredencialesMalas,
        "AU2002" or "S2101" => "La cuenta de SW Sapien está inactiva. Pregúntale a su soporte.",
        "AU2001" or "S2000" => "La cuenta de SW Sapien se quedó sin timbres.",
        // Un token que no sirve llega sin código: "El token debe contener 3 partes".
        "" when error.Mensaje.Contains("token", StringComparison.OrdinalIgnoreCase) => CredencialesMalas,
        _ => null,
    };

    /// <summary>
    /// Sin contar con el huso: la hora local leída como UTC hace que parezca de 5 a 8 horas más vieja, nunca más nueva.
    /// </summary>
    private bool EnPlazo(byte[] xml)
    {
        using var flujo = new MemoryStream(xml);
        var fecha = DateTime.Parse(XDocument.Load(flujo).Root!.Attribute("Fecha")!.Value, CultureInfo.InvariantCulture);
        return reloj.GetUtcNow().UtcDateTime - fecha < SeguroEnPlazo;
    }

    /// <summary>Los del SAT y los de su catálogo que hablan del comprobante. CO1000 es una falla suya y CFDI3307 no aplica aquí.</summary>
    [GeneratedRegex(@"^(30[1-68]|40[12]|CFDI\d{5}|CO100[1-9]|CC300\d)$")]
    private static partial Regex EsRechazo();

    /// <summary>{ "message": "CFDI40148 - …", "messageDetail": "…", "status": "error" }.</summary>
    private sealed partial record ErrorDeSw(string Codigo, string Mensaje, string Detalle)
    {
        /// <summary>Lo que dice SW y, si se reconoce el campo del SAT, qué dato de ZURQEN es.</summary>
        public string ParaCorregir => string.Join(
            ' ', new[] { Mensaje, Detalle == Mensaje ? "" : Detalle, Dato(Mensaje) }.Where(t => t.Length > 0));

        /// <summary>Vacío si el cuerpo no es JSON.</summary>
        public static ErrorDeSw DeTexto(string cuerpo)
        {
            try
            {
                return De(Leer(cuerpo));
            }
            catch (JsonException)
            {
                return new ErrorDeSw(string.Empty, string.Empty, string.Empty);
            }
        }

        public static ErrorDeSw De(JsonElement cuerpo)
        {
            var (mensaje, detalle) = (Texto(cuerpo, "message"), Texto(cuerpo, "messageDetail"));
            var partes = ConCodigo().Match(mensaje);
            return partes.Success
                ? new ErrorDeSw(partes.Groups["codigo"].Value, partes.Groups["mensaje"].Value, detalle)
                : new ErrorDeSw(string.Empty, mensaje, detalle);
        }

        private static string Dato(string mensaje) => mensaje switch
        {
            _ when mensaje.Contains("UsoCFDI", StringComparison.OrdinalIgnoreCase) => "Revisa el uso del CFDI.",
            _ when mensaje.Contains("DomicilioFiscalReceptor", StringComparison.OrdinalIgnoreCase) =>
                "Revisa el código postal del domicilio fiscal del cliente.",
            _ when mensaje.Contains("RegimenFiscalReceptor", StringComparison.OrdinalIgnoreCase) => "Revisa el régimen fiscal del cliente.",
            _ when mensaje.Contains("Nombre del receptor", StringComparison.OrdinalIgnoreCase) =>
                "Revisa el nombre fiscal del cliente: va como en su constancia.",
            _ => string.Empty,
        };

        /// <summary>"AU2000 - El usuario…" o "307. El comprobante…".</summary>
        [GeneratedRegex(@"^(?<codigo>[A-Za-z]*\d+)\s*[-.]\s*(?<mensaje>.+)$", RegexOptions.Singleline)]
        private static partial Regex ConCodigo();
    }
}

internal static class RegistroDeSwSapien
{
    public static void AgregarSwSapien(this IServiceCollection servicios)
    {
        servicios.AgregarClienteDelPac(PacSwSapien.Cliente);
        servicios.AddSingleton<IProveedorTimbrado, PacSwSapien>();
    }
}
