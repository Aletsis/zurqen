using Microsoft.EntityFrameworkCore;
using Zurqen.Nucleo.Aplicacion.Tareas;
using Zurqen.Nucleo.Infraestructura.Datos;

namespace Zurqen.Nucleo.Infraestructura.Tareas;

public sealed class EmpresasConModuloEf(NucleoDbContext db) : IEmpresasConModulo
{
    public async Task<IReadOnlyList<Guid>> ListarAsync(string modulo, CancellationToken ct) =>
        await db.Database.SqlQuery<Guid>($"SELECT nucleo.empresas_con_modulo({modulo}) AS \"Value\"").ToListAsync(ct);
}
