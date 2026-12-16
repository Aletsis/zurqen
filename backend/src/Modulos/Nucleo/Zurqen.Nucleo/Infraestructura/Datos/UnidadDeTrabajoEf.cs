using Microsoft.EntityFrameworkCore;
using Npgsql;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio;

namespace Zurqen.Nucleo.Infraestructura.Datos;

/// <summary>
/// Guarda los cambios. Si un repositorio abrió una transacción para bloquear filas antes de leer (por ejemplo,
/// <c>BloquearDireccionAsync</c>), la confirma al guardar; si el caso de uso termina sin guardar, se revierte al
/// liberar el contexto con la petición.
/// </summary>
public sealed class UnidadDeTrabajoEf(NucleoDbContext db) : IUnidadDeTrabajo
{
    public async Task<Resultado> GuardarCambiosAsync(CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
            if (db.Database.CurrentTransaction is { } transaccion)
            {
                await transaccion.CommitAsync(ct);
                await transaccion.DisposeAsync();
            }

            return Resultado.Exito();
        }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            return new ErrorDeConflicto("El registro ya existe.");
        }
    }
}
