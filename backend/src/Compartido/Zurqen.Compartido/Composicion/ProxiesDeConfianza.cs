using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Zurqen.Compartido.Composicion;

/// <summary>
/// La IP del cliente detrás del proxy HTTPS (S1, D7): <c>X-Forwarded-For</c> y <c>X-Forwarded-Proto</c> solo se
/// aceptan de los proxies configurados. Sin lista no se confía en nadie y la IP es la de la conexión, así que nadie
/// puede escribir otra IP en la bitácora ni saltarse el límite de peticiones por IP con un encabezado.
/// </summary>
public static class ProxiesDeConfianza
{
    /// <summary>IPs o redes (CIDR, por ejemplo <c>10.0.0.0/8</c>) de los proxies; el del servidor llega en el S6.</summary>
    public const string Clave = "Zurqen:ProxiesDeConfianza";

    public static void AgregarProxiesDeConfianza(this IHostApplicationBuilder builder)
    {
        var proxies = builder.Configuration.GetSection(Clave).Get<string[]>() ?? [];
        builder.Services.Configure<ForwardedHeadersOptions>(o => Configurar(o, proxies));
    }

    public static void Configurar(ForwardedHeadersOptions opciones, IEnumerable<string> proxies)
    {
        // Por omisión ASP.NET Core confía en localhost: aquí solo cuenta la lista configurada.
        opciones.KnownProxies.Clear();
        opciones.KnownIPNetworks.Clear();
        foreach (var proxy in proxies)
        {
            if (IPAddress.TryParse(proxy, out var ip))
            {
                opciones.KnownProxies.Add(ip);
            }
            else if (System.Net.IPNetwork.TryParse(proxy, out var red))
            {
                opciones.KnownIPNetworks.Add(red);
            }
            else
            {
                throw new InvalidOperationException(
                    $"{Clave} tiene \"{proxy}\", que no es una IP ni una red (por ejemplo 10.0.0.0/8).");
            }
        }

        // Con las dos listas vacías, ForwardedHeadersMiddleware acepta los encabezados de cualquier origen: sin proxies
        // configurados no se procesa ninguno.
        opciones.ForwardedHeaders = opciones.KnownProxies.Count + opciones.KnownIPNetworks.Count > 0
            ? ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto
            : ForwardedHeaders.None;
    }
}
