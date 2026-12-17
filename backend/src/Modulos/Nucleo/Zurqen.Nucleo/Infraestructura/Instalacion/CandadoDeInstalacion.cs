using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Nucleo.Aplicacion.Instalacion;

namespace Zurqen.Nucleo.Infraestructura.Instalacion;

/// <summary>
/// Al arrancar la API o el Worker (sin comando), comprueba que la base diga el mismo modo de instalación que la
/// configuración (RNF-SEG-06); si no, el host no arranca y dice por qué. Los comandos del Worker no arrancan el host,
/// así que <c>cambiar-modo-de-instalacion</c> funciona justo cuando no coinciden.
/// </summary>
public sealed class CandadoDeInstalacion(IServiceScopeFactory alcances) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        await using var alcance = alcances.CreateAsyncScope();
        var manejador = alcance.ServiceProvider.GetRequiredService<IManejador<ComprobarInstalacion, SinContenido>>();
        if ((await manejador.ManejarAsync(new ComprobarInstalacion(), cancellationToken)).Error is { } error)
        {
            throw new InvalidOperationException(error.Mensaje);
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
