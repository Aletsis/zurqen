using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Zurqen.Nucleo.Infraestructura.Tareas;

public static class TareasDelHost
{
    /// <summary>Con <c>false</c>, el Worker arranca sin ejecutar tareas: para darle mantenimiento a la base, y en las pruebas.</summary>
    public const string ClaveActivas = "Zurqen:Tareas:Activas";

    /// <summary>Ejecuta las tareas de los módulos en este host. Solo lo llama el Worker.</summary>
    public static void EjecutarTareas(this IHostApplicationBuilder builder)
    {
        if (builder.Configuration.GetValue(ClaveActivas, true))
        {
            builder.Services.AddHostedService<EjecutorDeTareas>();
        }
    }
}
