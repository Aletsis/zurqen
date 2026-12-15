using Microsoft.EntityFrameworkCore;
using Npgsql;
using Zurqen.Nucleo.Aplicacion.Comun;
using Zurqen.Nucleo.Dominio.Comun;

namespace Zurqen.Nucleo.Infraestructura.Datos;

public sealed class UnidadDeTrabajoEf(ZurqenDbContext db) : IUnidadDeTrabajo
{
    public async Task<Resultado> GuardarCambiosAsync(CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
            return Resultado.Exito();
        }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            return new ErrorDeConflicto("El registro ya existe.");
        }
    }
}
