using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Zurqen.Compartido.Composicion;

namespace Zurqen.Compartido.Tests.Composicion;

/// <summary>S1, D7: la IP de la bitácora solo se toma de X-Forwarded-For si la manda un proxy de confianza.</summary>
public sealed class ProxiesDeConfianzaTests
{
    private const string Cliente = "198.51.100.20";

    private static ForwardedHeadersOptions Opciones(params string[] proxies)
    {
        var opciones = new ForwardedHeadersOptions();
        ProxiesDeConfianza.Configurar(opciones, proxies);
        return opciones;
    }

    /// <summary>La IP que queda en la petición después del middleware, si llega desde <paramref name="origen"/>.</summary>
    private static async Task<(IPAddress? Ip, string Esquema)> IpDelCliente(ForwardedHeadersOptions opciones, string origen)
    {
        var contexto = new DefaultHttpContext { Connection = { RemoteIpAddress = IPAddress.Parse(origen) } };
        contexto.Request.Scheme = "http";
        contexto.Request.Headers["X-Forwarded-For"] = Cliente;
        contexto.Request.Headers["X-Forwarded-Proto"] = "https";
        var middleware = new ForwardedHeadersMiddleware(_ => Task.CompletedTask, NullLoggerFactory.Instance, Options.Create(opciones));
        await middleware.Invoke(contexto);
        return (contexto.Connection.RemoteIpAddress, contexto.Request.Scheme);
    }

    [Fact]
    public async Task Sin_proxies_configurados_no_confia_ni_en_localhost()
    {
        var opciones = Opciones();

        Assert.Equal(ForwardedHeaders.None, opciones.ForwardedHeaders);
        Assert.Equal((IPAddress.Loopback, "http"), await IpDelCliente(opciones, "127.0.0.1"));
        Assert.Equal((IPAddress.Parse("203.0.113.9"), "http"), await IpDelCliente(opciones, "203.0.113.9"));
    }

    [Fact]
    public async Task Acepta_el_cliente_y_el_esquema_que_manda_un_proxy_de_confianza()
    {
        var opciones = Opciones("10.0.0.5");

        Assert.Equal((IPAddress.Parse(Cliente), "https"), await IpDelCliente(opciones, "10.0.0.5"));
        Assert.Equal((IPAddress.Parse("10.0.0.6"), "http"), await IpDelCliente(opciones, "10.0.0.6"));
    }

    [Fact]
    public async Task Acepta_redes_en_notacion_cidr()
    {
        var opciones = Opciones("10.0.0.0/8", "::1");

        Assert.Equal([IPAddress.IPv6Loopback], opciones.KnownProxies);
        Assert.Equal((IPAddress.Parse(Cliente), "https"), await IpDelCliente(opciones, "10.20.30.40"));
        Assert.Equal((IPAddress.Parse("192.168.0.1"), "http"), await IpDelCliente(opciones, "192.168.0.1"));
    }

    [Fact]
    public void Un_valor_que_no_es_ip_ni_red_detiene_el_arranque()
    {
        var ex = Assert.Throws<InvalidOperationException>(() => Opciones("proxy.local"));

        Assert.Equal(
            "Zurqen:ProxiesDeConfianza tiene \"proxy.local\", que no es una IP ni una red (por ejemplo 10.0.0.0/8).",
            ex.Message);
    }

    [Fact]
    public void Lee_la_lista_de_la_configuracion()
    {
        var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings());
        builder.Configuration.AddInMemoryCollection([
            KeyValuePair.Create<string, string?>("Zurqen:ProxiesDeConfianza:0", "10.0.0.5"),
            KeyValuePair.Create<string, string?>("Zurqen:ProxiesDeConfianza:1", "172.16.0.0/12"),
        ]);

        builder.AgregarProxiesDeConfianza();
        var opciones = builder.Services.BuildServiceProvider().GetRequiredService<IOptions<ForwardedHeadersOptions>>().Value;

        Assert.Equal([IPAddress.Parse("10.0.0.5")], opciones.KnownProxies);
        Assert.Equal([System.Net.IPNetwork.Parse("172.16.0.0/12")], opciones.KnownIPNetworks);
        Assert.Equal(ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto, opciones.ForwardedHeaders);
    }

    [Fact]
    public void Sin_la_clave_no_confia_en_nadie()
    {
        var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings());

        builder.AgregarProxiesDeConfianza();
        var opciones = builder.Services.BuildServiceProvider().GetRequiredService<IOptions<ForwardedHeadersOptions>>().Value;

        Assert.Empty(opciones.KnownProxies);
        Assert.Empty(opciones.KnownIPNetworks);
        Assert.Equal(ForwardedHeaders.None, opciones.ForwardedHeaders);
    }
}
