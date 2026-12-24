using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Zurqen.Compartido.Infraestructura;
using Zurqen.Nucleo.Aplicacion.Tareas;
using Zurqen.Nucleo.Contratos.Tareas;

namespace Zurqen.Nucleo.Infraestructura.Tareas;

/// <summary>
/// Repite cada <see cref="ITareaPorEmpresa"/> en las empresas que tienen activo su módulo (S3, D4). La falla de una empresa se
/// registra y no detiene a las demás ni a la siguiente vuelta. Solo corre en el Worker.
/// </summary>
public sealed class EjecutorDeTareas(
    IEnumerable<TareaRegistrada> tareas, IServiceScopeFactory alcances, TimeProvider reloj, ILogger<EjecutorDeTareas> registro)
    : BackgroundService
{
    /// <summary>Una empresa que espera al PAC no debe detener a las demás.</summary>
    private const int EmpresasALaVez = 4;

    protected override Task ExecuteAsync(CancellationToken stoppingToken) =>
        Task.WhenAll(tareas.Select(t => RepetirAsync(t, stoppingToken)));

    private async Task RepetirAsync(TareaRegistrada tarea, CancellationToken ct)
    {
        while (true)
        {
            await RecorrerAsync(tarea, ct);
            await Task.Delay(tarea.Cada, reloj, ct);
        }
    }

    private async Task RecorrerAsync(TareaRegistrada tarea, CancellationToken ct)
    {
        try
        {
            await Parallel.ForEachAsync(
                await EmpresasAsync(tarea.Modulo, ct),
                new ParallelOptions { MaxDegreeOfParallelism = EmpresasALaVez, CancellationToken = ct },
                async (empresaId, c) => await EjecutarAsync(tarea, empresaId, c));
        }
        catch (Exception e) when (!ct.IsCancellationRequested)
        {
            // Por ejemplo, la base no responde: se intenta en la siguiente vuelta.
            registro.LogError(e, "No se pudieron leer las empresas para la tarea {Tarea}.", tarea.Tipo.Name);
        }
    }

    private async Task<IReadOnlyList<Guid>> EmpresasAsync(string modulo, CancellationToken ct)
    {
        await using var alcance = alcances.CreateAsyncScope();
        return await alcance.ServiceProvider.GetRequiredService<IEmpresasConModulo>().ListarAsync(modulo, ct);
    }

    private async Task EjecutarAsync(TareaRegistrada tarea, Guid empresaId, CancellationToken ct)
    {
        try
        {
            await using var alcance = alcances.CreateAsyncScope();
            var servicios = alcance.ServiceProvider;
            servicios.GetRequiredService<EmpresaActual>().Establecer(empresaId);
            servicios.GetRequiredService<TareaActual>().Iniciar();
            await ((ITareaPorEmpresa)servicios.GetRequiredService(tarea.Tipo)).EjecutarAsync(ct);
        }
        catch (Exception e) when (!ct.IsCancellationRequested)
        {
            registro.LogError(e, "La tarea {Tarea} falló en la empresa {EmpresaId}.", tarea.Tipo.Name, empresaId);
        }
    }
}
