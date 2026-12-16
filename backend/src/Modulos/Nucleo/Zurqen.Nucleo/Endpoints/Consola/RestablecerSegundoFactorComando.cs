using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Composicion;
using Zurqen.Nucleo.Aplicacion.Usuarios;

namespace Zurqen.Nucleo.Endpoints.Consola;

/// <summary><c>restablecer-segundo-factor --correo …</c> (RF-NUC-02; desde la pantalla, Configuración › Usuarios).</summary>
internal sealed class RestablecerSegundoFactorComando : IComandoDeConsola
{
    public string Nombre => "restablecer-segundo-factor";

    public string Descripcion =>
        "Quita el segundo factor de la persona (perdió el teléfono y sus códigos de recuperación) y cierra sus "
        + "sesiones. Argumento: --correo.";

    public async Task<int> EjecutarAsync(
        IServiceProvider servicios, IConfiguration argumentos, TextWriter salida, TextWriter errores, CancellationToken ct)
    {
        var manejador = servicios.GetRequiredService<IManejador<RestablecerSegundoFactor, SegundoFactorRestablecido>>();
        var resultado = await manejador.ManejarAsync(new RestablecerSegundoFactor(argumentos["correo"]), ct);

        if (resultado.Error is { } error)
        {
            await errores.WriteLineAsync(TextoDeConsola.Error(error));
            return 1;
        }

        await salida.WriteLineAsync($"Se quitó el segundo factor de {resultado.Valor.Correo}.");
        await salida.WriteLineAsync("Si su función lo exige, ZURQEN le pedirá activarlo de nuevo al entrar.");
        return 0;
    }
}
