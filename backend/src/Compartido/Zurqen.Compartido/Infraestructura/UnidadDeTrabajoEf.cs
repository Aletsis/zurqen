using Microsoft.EntityFrameworkCore;
using Npgsql;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio;

namespace Zurqen.Compartido.Infraestructura;

/// <summary>
/// Guarda los cambios de todos los módulos que usó la petición en una sola transacción (S2, D4). Si un repositorio la abrió
/// para bloquear filas antes de leer, la confirma; si el caso de uso termina sin guardar, se revierte con la petición.
/// </summary>
public sealed class UnidadDeTrabajoEf(TransaccionCompartida transaccion) : IUnidadDeTrabajo
{
    public async Task<Resultado> GuardarCambiosAsync(CancellationToken ct)
    {
        await transaccion.IniciarAsync(ct);
        try
        {
            foreach (var contexto in transaccion.Contextos)
            {
                await contexto.SaveChangesAsync(ct);
            }
        }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // Nada queda a medias: también se revierte lo que ya había guardado otro módulo, como un folio tomado.
            await transaccion.RevertirAsync(ct);
            return new ErrorDeConflicto("El registro ya existe.");
        }

        await transaccion.ConfirmarAsync(ct);
        return Resultado.Exito();
    }
}
