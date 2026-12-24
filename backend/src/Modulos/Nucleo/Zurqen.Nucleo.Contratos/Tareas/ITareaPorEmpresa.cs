using Microsoft.Extensions.DependencyInjection;

namespace Zurqen.Nucleo.Contratos.Tareas;

/// <summary>
/// Trabajo que el Worker repite en cada empresa que tiene activo el módulo (S3, D4). Corre en su propio alcance, con la empresa
/// ya puesta y bajo RLS, como una petición de la API. Puede haber más de un Worker: dos pueden correrla a la vez en la misma
/// empresa.
/// </summary>
public interface ITareaPorEmpresa
{
    Task EjecutarAsync(CancellationToken ct);
}

/// <summary>Una tarea y cada cuánto se repite.</summary>
/// <param name="Modulo">Solo corre en las empresas que lo tienen activo.</param>
public sealed record TareaRegistrada(Type Tipo, string Modulo, TimeSpan Cada);

public static class RegistroDeTareas
{
    /// <summary>La registran los dos hosts, pero solo el Worker la ejecuta.</summary>
    public static IServiceCollection AgregarTareaPorEmpresa<T>(this IServiceCollection servicios, string modulo, TimeSpan cada)
        where T : class, ITareaPorEmpresa =>
        servicios.AddScoped<T>().AddSingleton(new TareaRegistrada(typeof(T), modulo, cada));
}
