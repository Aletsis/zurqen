using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Zurqen.Compartido.Infraestructura;

/// <summary>
/// La transacción de la petición (S2, D4), una para los contextos de todos los módulos: un folio del Núcleo y el documento
/// de otro módulo se confirman o se revierten juntos. Si nadie la confirma, se revierte al terminar la petición.
/// </summary>
public sealed class TransaccionCompartida
{
    private readonly List<DbContext> contextos = [];

    /// <summary>Los contextos que se han usado en la petición, en el orden en que se crearon.</summary>
    internal IReadOnlyList<DbContext> Contextos => contextos;

    private List<IDbContextTransaction> Abiertas => [.. contextos.Select(c => c.Database.CurrentTransaction).OfType<IDbContextTransaction>()];

    internal void Inscribir(DbContext contexto) => contextos.Add(contexto);

    /// <summary>
    /// Abre la transacción, si no la hay, e incluye en ella a todos los contextos. Va antes de bloquear filas: los candados
    /// duran hasta que la unidad de trabajo guarda.
    /// </summary>
    public async Task IniciarAsync(CancellationToken ct)
    {
        var actual = Abiertas.FirstOrDefault() ?? await contextos[0].Database.BeginTransactionAsync(ct);
        foreach (var contexto in contextos.Where(c => c.Database.CurrentTransaction is null))
        {
            await contexto.Database.UseTransactionAsync(actual.GetDbTransaction(), ct);
        }
    }

    internal Task ConfirmarAsync(CancellationToken ct) => TerminarAsync(t => t.CommitAsync(ct));

    internal Task RevertirAsync(CancellationToken ct) => TerminarAsync(t => t.RollbackAsync(ct));

    private async Task TerminarAsync(Func<IDbContextTransaction, Task> terminar)
    {
        // Para la base es una sola: basta terminarla en un contexto y soltarla en los demás.
        var abiertas = Abiertas;
        await terminar(abiertas[0]);
        foreach (var transaccion in abiertas)
        {
            await transaccion.DisposeAsync();
        }
    }
}
