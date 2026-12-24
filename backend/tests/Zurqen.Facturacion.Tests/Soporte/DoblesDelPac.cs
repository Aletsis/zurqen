using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Zurqen.Compartido.Aplicacion.Cifrado;
using Zurqen.Compartido.Dominio;
using Zurqen.Facturacion.Aplicacion.Pac;
using Zurqen.Facturacion.Dominio.Cfdi;
using Zurqen.Facturacion.Dominio.Pac;
using Zurqen.Facturacion.Infraestructura.Pac;

namespace Zurqen.Facturacion.Tests.Soporte;

/// <summary>"Cifra" anotando el contexto, y exige el mismo para abrirlo.</summary>
internal sealed class CifradorFalso : ICifradorDeSecretos
{
    public SecretoCifrado Cifrar(ReadOnlySpan<byte> claro, string contexto) =>
        new(1, Encoding.UTF8.GetBytes($"{contexto}|{Encoding.UTF8.GetString(claro)}"));

    public byte[] Descifrar(SecretoCifrado secreto, string contexto)
    {
        var texto = Encoding.UTF8.GetString(secreto.Sobre);
        return texto.StartsWith(contexto + "|", StringComparison.Ordinal)
            ? Encoding.UTF8.GetBytes(texto[(contexto.Length + 1)..])
            : throw new CryptographicException("Otro contexto.");
    }
}

/// <summary>Un PAC que contesta lo que se le diga y anota lo que recibió.</summary>
internal sealed class PacFalso(string clave = "Falso") : IProveedorTimbrado
{
    public string Clave => clave;

    public string Nombre => $"PAC {clave}";

    public IReadOnlyList<AmbienteDelPac> Ambientes { get; init; } = [AmbienteDelPac.Pruebas, AmbienteDelPac.Produccion];

    public IReadOnlyList<FormaDeAcceso> FormasDeAcceso { get; init; } = [FormaDeAcceso.Token, FormaDeAcceso.UsuarioYContrasena];

    public Func<byte[], Task<RespuestaDelPac>> AlTimbrar { get; set; } = _ => throw new NotSupportedException();

    public Func<byte[], Task<RespuestaDelPac>> AlBuscar { get; set; } = _ => throw new NotSupportedException();

    public string? ProblemaAlProbar { get; set; }

    public List<AccesoAlPac> Accesos { get; } = [];

    public EmisorDeFactura? Emisor { get; private set; }

    public CancellationToken Cancelacion { get; private set; }

    public Task<RespuestaDelPac> TimbrarAsync(CfdiParaElPac cfdi, AccesoAlPac acceso, CancellationToken ct)
    {
        Accesos.Add(acceso);
        Cancelacion = ct;
        return AlTimbrar(cfdi.Xml);
    }

    public Task<RespuestaDelPac> BuscarAsync(CfdiParaElPac cfdi, AccesoAlPac acceso, CancellationToken ct)
    {
        Accesos.Add(acceso);
        return AlBuscar(cfdi.Xml);
    }

    public Task<string?> ProbarAsync(AccesoAlPac acceso, EmisorDeFactura emisor, CancellationToken ct)
    {
        Accesos.Add(acceso);
        Emisor = emisor;
        return Task.FromResult(ProblemaAlProbar);
    }
}

internal sealed class CuentasDePacEnMemoria : ICuentasDePacRepositorio
{
    public List<CuentaDePac> Guardadas { get; } = [];

    public Task<CuentaDePac?> ObtenerActivaAsync(CancellationToken ct) =>
        Task.FromResult(Guardadas.SingleOrDefault(c => c.Activa));

    public Task<CuentaDePac?> ObtenerActivaParaEmitirAsync(CancellationToken ct) => ObtenerActivaAsync(ct);

    public Task<CuentaDePac> ObtenerAsync(Guid id, CancellationToken ct) => Task.FromResult(Guardadas.Single(c => c.Id == id));

    public Task<IReadOnlyList<CuentaDePac>> ListarParaCambiarAsync(CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<CuentaDePac>>([.. Guardadas]);

    public void Agregar(CuentaDePac cuenta) => Guardadas.Add(cuenta);
}

internal sealed class EntornoFalso(string nombre) : IHostEnvironment
{
    public string EnvironmentName { get; set; } = nombre;

    public string ApplicationName { get; set; } = "Pruebas";

    public string ContentRootPath { get; set; } = "/";

    public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
}

internal static class Proveedores
{
    public static ProveedoresDePac De(string entorno, bool produccion, params IProveedorTimbrado[] registrados) =>
        new(
            registrados,
            new EntornoFalso(entorno),
            new ConfigurationBuilder()
                .AddInMemoryCollection([new(ProveedoresDePac.ClaveProduccion, produccion ? "true" : null)])
                .Build());
}
