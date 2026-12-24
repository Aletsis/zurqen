using Zurqen.Comercial;
using Zurqen.Compartido.Composicion;
using Zurqen.Facturacion;
using Zurqen.Fiscal;
using Zurqen.Nucleo;
using Zurqen.Nucleo.Infraestructura.Tareas;

namespace Zurqen.Worker;

/// <summary>Arma y ejecuta el host del Worker. Solo compone módulos: la lógica vive en los casos de uso.</summary>
public static class HostDelWorker
{
    /// <summary>Los módulos que compone el Worker; los mismos que la API.</summary>
    public static IModulo[] Modulos() => [new ModuloNucleo(), new ModuloFiscal(), new ModuloComercial(), new ModuloFacturacion()];

    public static IHost Construir(string[] args)
    {
        var builder = Host.CreateApplicationBuilder(args);
        builder.ExigirRolDeAplicacion();
        builder.ExigirModoDeInstalacion();
        builder.AgregarAlmacenDeArchivos();
        builder.AgregarLlaveMaestra();
        builder.Services.AgregarModulos(builder.Configuration, Modulos());
        builder.EjecutarTareas();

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
    /// Sin comando, corre las tareas en segundo plano hasta que se detenga el proceso; con un comando, lo ejecuta en
    /// su propio alcance y termina. Los comandos los registra cada módulo (<see cref="IComandoDeConsola"/>).
    /// </summary>
    public static async Task<int> EjecutarAsync(
        string[] args, TextWriter salida, TextWriter errores, CancellationToken ct)
    {
        using var host = Construir(args);

        if (Comando(args) is { } nombre)
        {
            var comandos = host.Services.GetServices<IComandoDeConsola>().ToList();
            if (comandos.SingleOrDefault(c => c.Nombre == nombre) is not { } comando)
            {
                await errores.WriteLineAsync($"Comando desconocido: {nombre}. Comandos disponibles:");
                foreach (var disponible in comandos.OrderBy(c => c.Nombre))
                {
                    await errores.WriteLineAsync($"  {disponible.Nombre}: {disponible.Descripcion}");
                }

                return 1;
            }

            await using var alcance = host.Services.CreateAsyncScope();
            return await comando.EjecutarAsync(
                alcance.ServiceProvider, host.Services.GetRequiredService<IConfiguration>(), salida, errores, ct);
        }

        try
        {
            await host.RunAsync(ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // Lo detuvieron mientras arrancaba (por ejemplo, mientras el candado del modo de instalación leía la
            // base): es una detención normal, no una falla.
        }

        return 0;
    }
}
