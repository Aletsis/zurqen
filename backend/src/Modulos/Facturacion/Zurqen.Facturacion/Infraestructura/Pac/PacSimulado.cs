using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using System.Xml.Linq;
using Zurqen.Facturacion.Aplicacion.Pac;
using Zurqen.Facturacion.Dominio.Cfdi;
using Zurqen.Facturacion.Dominio.Pac;

namespace Zurqen.Facturacion.Infraestructura.Pac;

/// <summary>
/// Un PAC de mentira para desarrollar y probar sin cuenta ni red (S3, PR 4a). El token o la contraseña dice cómo se porta; con
/// cualquier otro valor timbra. Solo existe en desarrollo (<see cref="ProveedoresDePac"/>), y sus timbres no valen nada.
/// </summary>
public sealed class PacSimulado(TimeProvider reloj) : IProveedorTimbrado
{
    public const string ClaveDelPac = "Simulado";

    /// <summary>Rechaza todo lo que se le manda.</summary>
    public const string Rechaza = "rechazar";

    /// <summary>Nunca contesta, y no timbra.</summary>
    public const string NoContesta = "sin-respuesta";

    /// <summary>Timbra, pero la primera respuesta de cada factura se pierde.</summary>
    public const string PierdeLaRespuesta = "respuesta-perdida";

    public const string SinTimbres = "sin-timbres";

    public const string CredencialesMalas = "credenciales-invalidas";

    /// <summary>Lo que ya timbró, mientras viva el proceso.</summary>
    private readonly ConcurrentDictionary<string, byte[]> timbrados = [];

    public string Clave => ClaveDelPac;

    public string Nombre => "PAC simulado";

    public IReadOnlyList<AmbienteDelPac> Ambientes => [AmbienteDelPac.Pruebas];

    public IReadOnlyList<FormaDeAcceso> FormasDeAcceso => [FormaDeAcceso.UsuarioYContrasena, FormaDeAcceso.Token];

    public Task<RespuestaDelPac> TimbrarAsync(CfdiParaElPac cfdi, AccesoAlPac acceso, CancellationToken ct)
    {
        var xml = cfdi.Xml;
        var huella = Huella(xml);
        if (timbrados.TryGetValue(huella, out var anterior))
        {
            return Task.FromResult<RespuestaDelPac>(new RespuestaDelPac.Timbrado(anterior));
        }

        return Task.FromResult<RespuestaDelPac>(ProblemaDeLaCuenta(acceso) is { } problema
            ? new RespuestaDelPac.CuentaConProblema(problema)
            : acceso.Secreto switch
            {
                Rechaza => new RespuestaDelPac.Rechazado(
                    "CFDI40148", "El código postal del receptor no coincide con el que tiene registrado el SAT."),
                NoContesta => new RespuestaDelPac.SinRespuesta("El PAC simulado no contestó."),
                PierdeLaRespuesta when timbrados.TryAdd(huella, ConTimbre(xml)) =>
                    new RespuestaDelPac.SinRespuesta("El PAC simulado timbró, pero se perdió su respuesta."),
                _ => new RespuestaDelPac.Timbrado(timbrados.GetOrAdd(huella, _ => ConTimbre(xml))),
            });
    }

    public Task<RespuestaDelPac> BuscarAsync(CfdiParaElPac cfdi, AccesoAlPac acceso, CancellationToken ct) =>
        Task.FromResult<RespuestaDelPac>(
            ProblemaDeLaCuenta(acceso) is { } problema ? new RespuestaDelPac.CuentaConProblema(problema)
            : acceso.Secreto == NoContesta ? new RespuestaDelPac.SinRespuesta("El PAC simulado no contestó.")
            : timbrados.TryGetValue(Huella(cfdi.Xml), out var timbrado) ? new RespuestaDelPac.Timbrado(timbrado)
            : new RespuestaDelPac.NoEncontrado());

    public Task<string?> ProbarAsync(AccesoAlPac acceso, EmisorDeFactura emisor, CancellationToken ct) =>
        Task.FromResult(ProblemaDeLaCuenta(acceso)
            ?? (acceso.Secreto == NoContesta ? "El PAC simulado no contestó." : null));

    private static string? ProblemaDeLaCuenta(AccesoAlPac acceso) => acceso.Secreto switch
    {
        SinTimbres => "La cuenta del PAC se quedó sin timbres.",
        CredencialesMalas => "El PAC no reconoce las credenciales de la empresa.",
        _ => null,
    };

    private static string Huella(byte[] xml) => Convert.ToHexString(SHA256.HashData(xml));

    /// <summary>El UUID sale del XML: el mismo CFDI recibe siempre el mismo.</summary>
    private byte[] ConTimbre(byte[] xml)
    {
        var cfdi = XDocument.Parse(Encoding.UTF8.GetString(xml), LoadOptions.PreserveWhitespace);
        var tfd = TimbreFiscal.EspacioDeNombres;
        cfdi.Root!.Add(new XElement(
            XNamespace.Get(XmlDelCfdi.EspacioDeNombres) + "Complemento",
            new XElement(
                XNamespace.Get(tfd) + "TimbreFiscalDigital",
                new XAttribute(XNamespace.Xmlns + "tfd", tfd),
                new XAttribute("Version", "1.1"),
                new XAttribute("UUID", new Guid(SHA256.HashData(xml).AsSpan(0, 16)).ToString().ToUpperInvariant()),
                new XAttribute(
                    "FechaTimbrado",
                    // El centro de México no tiene horario de verano.
                    reloj.GetUtcNow().ToOffset(TimeSpan.FromHours(-6)).ToString("yyyy-MM-ddTHH:mm:ss")),
                new XAttribute("RfcProvCertif", "AAA010101AAA"),
                new XAttribute("SelloCFD", cfdi.Root!.Attribute("Sello")!.Value),
                new XAttribute("NoCertificadoSAT", "00000000000000000000"),
                new XAttribute("SelloSAT", "U0lNVUxBRE8="))));
        return Encoding.UTF8.GetBytes(
            """<?xml version="1.0" encoding="UTF-8"?>""" + cfdi.ToString(SaveOptions.DisableFormatting));
    }
}
