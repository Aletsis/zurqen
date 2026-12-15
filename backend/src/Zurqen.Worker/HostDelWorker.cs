using Zurqen.Compartido.Composicion;
using Zurqen.Nucleo;

namespace Zurqen.Worker;

/// <summary>Arma y ejecuta el host del Worker. Solo compone módulos: la lógica vive en los casos de uso.</summary>
public static class HostDelWorker
{
    /// <summary>Los módulos que compone el Worker; los mismos que la API.</summary>
    public static IModulo[] Modulos() => [new ModuloNucleo()];

    public static IHost Construir(string[] args)
    {
        var builder = Host.CreateApplicationBuilder(args);
        builder.ExigirRolDeAplicacion();
        foreach (var modulo in Modulos())
        {
            modulo.RegistrarServicios(builder.Services, builder.Configuration);
        }

        return builder.Build();
    }

    /// <summary>
    /// El primer argumento que no es configuración. La configuración llega como <c>--clave=valor</c> o
    /// <c>--clave valor</c> (por ejemplo <c>--environment Development</c>), así que el valor no es un comando.
    /// </summary>
    public static string? Comando(IReadOnlyList<string> args)
    {
        for (var i = 0; i < args.Count; i++)
        {
            if (args[i].StartsWith('-') || args[i].StartsWith('/'))
            {
                if (!args[i].Contains('='))
                {
                    i++;
                }

                continue;
            }

            return args[i];
        }

        return null;
    }

    /// <summary>
    /// Sin comando, corre las tareas en segundo plano hasta que se detenga el proceso; con un comando, lo ejecuta y
    /// termina. Los comandos (crear-empresa-inicial, restablecer-contrasena) llegan en el PR 3 del S1.
    /// </summary>
    public static async Task<int> EjecutarAsync(string[] args, TextWriter errores, CancellationToken ct)
    {
        using var host = Construir(args);

        if (Comando(args) is { } comando)
        {
            await errores.WriteLineAsync($"Comando desconocido: {comando}.");
            return 1;
        }

        await host.RunAsync(ct);
        return 0;
    }
}
