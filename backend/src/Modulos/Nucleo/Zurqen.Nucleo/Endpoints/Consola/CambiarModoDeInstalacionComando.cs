using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Composicion;
using Zurqen.Nucleo.Aplicacion.Instalacion;

namespace Zurqen.Nucleo.Endpoints.Consola;

/// <summary><c>cambiar-modo-de-instalacion --modo Dedicada|Compartida</c> (RNF-SEG-06).</summary>
internal sealed class CambiarModoDeInstalacionComando : IComandoDeConsola
{
    public string Nombre => "cambiar-modo-de-instalacion";

    public string Descripcion =>
        "Cambia el modo con que se instaló ZURQEN: Dedicada (un solo dueño y sus empresas) o Compartida (SaaS). "
        + "Después cambia Zurqen:Instalacion en la API y el Worker. Argumento: --modo.";

    public async Task<int> EjecutarAsync(
        IServiceProvider servicios, IConfiguration argumentos, TextWriter salida, TextWriter errores, CancellationToken ct)
    {
        var manejador = servicios
            .GetRequiredService<IManejador<CambiarModoDeInstalacion, ModoDeInstalacionCambiado>>();
        var resultado = await manejador.ManejarAsync(new CambiarModoDeInstalacion(argumentos["modo"]), ct);

        if (resultado.Error is { } error)
        {
            await errores.WriteLineAsync(TextoDeConsola.Error(error));
            return 1;
        }

        var (anterior, nuevo) = resultado.Valor;
        await salida.WriteLineAsync(anterior is { } modo
            ? $"La instalación pasó de {modo} a {nuevo}."
            : $"La base no tenía modo de instalación; quedó como {nuevo}.");
        await salida.WriteLineAsync(
            $"Pon {SeguridadDelHost.ClaveModoDeInstalacion}={nuevo} en la configuración de la API y del Worker antes "
            + "de volver a arrancarlos; con otro valor no arrancan.");
        return 0;
    }
}
