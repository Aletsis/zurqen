using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Composicion;
using Zurqen.Nucleo.Aplicacion.Usuarios;

namespace Zurqen.Nucleo.Endpoints.Consola;

/// <summary><c>restablecer-contrasena --correo …</c></summary>
internal sealed class RestablecerContrasenaComando : IComandoDeConsola
{
    public string Nombre => "restablecer-contrasena";

    public string Descripcion =>
        "Genera una contraseña temporal para la persona, la desbloquea y cierra sus sesiones. Argumento: --correo.";

    public async Task<int> EjecutarAsync(
        IServiceProvider servicios, IConfiguration argumentos, TextWriter salida, TextWriter errores, CancellationToken ct)
    {
        var manejador = servicios.GetRequiredService<IManejador<RestablecerContrasena, ContrasenaRestablecida>>();
        var resultado = await manejador.ManejarAsync(new RestablecerContrasena(argumentos["correo"]), ct);

        if (resultado.Error is { } error)
        {
            await errores.WriteLineAsync(TextoDeConsola.Error(error));
            return 1;
        }

        await salida.WriteLineAsync($"Contraseña temporal de {resultado.Valor.Correo}: {resultado.Valor.ContrasenaTemporal}");
        await salida.WriteLineAsync("Entrégala por un medio seguro; ZURQEN pedirá cambiarla al entrar.");
        return 0;
    }
}
