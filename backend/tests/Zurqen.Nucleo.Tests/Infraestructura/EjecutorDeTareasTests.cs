using System.Collections.Concurrent;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Infraestructura;
using Zurqen.Nucleo.Aplicacion.Tareas;
using Zurqen.Nucleo.Contratos.Tareas;
using Zurqen.Nucleo.Infraestructura.Tareas;

namespace Zurqen.Nucleo.Tests.Infraestructura;

/// <summary>S3, D4: el Worker repite cada tarea en las empresas con su módulo activo, una por una y sin que se estorben.</summary>
public sealed class EjecutorDeTareasTests
{
    private static readonly TimeSpan Limite = TimeSpan.FromSeconds(10);

    private readonly Guid una = Guid.CreateVersion7();
    private readonly Guid otra = Guid.CreateVersion7();
    private readonly Bitacora vistas = new();
    private readonly Empresas empresas = new();
    private readonly Registro registro = new();

    /// <summary>En qué empresas corrió, y si el alcance decía que era una tarea.</summary>
    private sealed class Bitacora
    {
        public BlockingCollection<(Guid? Empresa, bool EsTarea)> Vueltas { get; } = [];

        public Guid? Falla { get; set; }
    }

    private sealed class Tarea(IEmpresaActual empresa, TareaActual actual, Bitacora vistas) : ITareaPorEmpresa
    {
        public Task EjecutarAsync(CancellationToken ct)
        {
            vistas.Vueltas.Add((empresa.EmpresaId, actual.EnCurso), ct);
            return empresa.EmpresaId == vistas.Falla ? throw new InvalidOperationException("Se rompió.") : Task.CompletedTask;
        }
    }

    private sealed class Empresas : IEmpresasConModulo
    {
        public Guid[] Activas { get; set; } = [];

        public string? Pedido { get; private set; }

        public int FallasPendientes { get; set; }

        public Task<IReadOnlyList<Guid>> ListarAsync(string modulo, CancellationToken ct)
        {
            Pedido = modulo;
            return FallasPendientes-- > 0
                ? throw new InvalidOperationException("La base no responde.")
                : Task.FromResult<IReadOnlyList<Guid>>(Activas);
        }
    }

    private sealed class Registro : ILogger<EjecutorDeTareas>
    {
        public ConcurrentQueue<string> Errores { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel nivel, EventId id, TState estado, Exception? e, Func<TState, Exception?, string> formato)
        {
            // BackgroundService también registra lo suyo.
            if (nivel == LogLevel.Error)
            {
                Errores.Enqueue($"{formato(estado, e)} {e?.Message}");
            }
        }
    }

    private async Task Correr(TimeSpan cada, Action mientras)
    {
        await using var servicios = new ServiceCollection()
            .AgregarMultiempresa()
            .AgregarTareaPorEmpresa<Tarea>("ventas", cada)
            .AddScoped<TareaActual>()
            .AddSingleton(vistas)
            .AddSingleton<IEmpresasConModulo>(empresas)
            .BuildServiceProvider();
        using var ejecutor = new EjecutorDeTareas(
            servicios.GetServices<TareaRegistrada>(), servicios.GetRequiredService<IServiceScopeFactory>(), TimeProvider.System,
            registro);
        await ejecutor.StartAsync(default);
        mientras();
        await ejecutor.StopAsync(default).WaitAsync(Limite);
    }

    private (Guid? Empresa, bool EsTarea) Siguiente()
    {
        Assert.True(vistas.Vueltas.TryTake(out var vuelta, Limite), "La tarea no corrió.");
        return vuelta;
    }

    [Fact]
    public async Task Corre_en_cada_empresa_con_su_modulo_en_un_alcance_propio()
    {
        empresas.Activas = [una, otra];

        await Correr(TimeSpan.FromHours(1), () =>
            Assert.Equal(
                new[] { ((Guid?)una, true), (otra, true) }.Order(), new[] { Siguiente(), Siguiente() }.Order()));

        Assert.Equal("ventas", empresas.Pedido);
        // Hasta la siguiente hora no vuelve a correr.
        Assert.Empty(vistas.Vueltas);
        Assert.Empty(registro.Errores);
    }

    [Fact]
    public async Task La_falla_de_una_empresa_no_detiene_a_las_demas_ni_a_la_siguiente_vuelta()
    {
        empresas.Activas = [una, otra];
        vistas.Falla = una;

        await Correr(TimeSpan.FromMilliseconds(1), () =>
        {
            var vistasPorEmpresa = Enumerable.Range(0, 6).Select(_ => Siguiente().Empresa).ToList();
            Assert.True(vistasPorEmpresa.Count(e => e == una) >= 2);
            Assert.True(vistasPorEmpresa.Count(e => e == otra) >= 2);
        });

        Assert.Contains($"La tarea Tarea falló en la empresa {una}. Se rompió.", registro.Errores);
        Assert.DoesNotContain(registro.Errores, e => e.Contains(otra.ToString()));
    }

    [Fact]
    public async Task Si_no_puede_leer_las_empresas_lo_intenta_en_la_siguiente_vuelta()
    {
        empresas.Activas = [una];
        empresas.FallasPendientes = 1;

        await Correr(TimeSpan.FromMilliseconds(1), () => Assert.Equal(una, Siguiente().Empresa));

        Assert.Equal(["No se pudieron leer las empresas para la tarea Tarea. La base no responde."], registro.Errores);
    }
}
