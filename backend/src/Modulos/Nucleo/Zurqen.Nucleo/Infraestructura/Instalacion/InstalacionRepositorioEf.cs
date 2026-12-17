using Microsoft.EntityFrameworkCore;
using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Aplicacion.Instalacion;
using Zurqen.Nucleo.Dominio.Instalacion;
using Zurqen.Nucleo.Infraestructura.Datos;

namespace Zurqen.Nucleo.Infraestructura.Instalacion;

public sealed class InstalacionRepositorioEf(NucleoDbContext db) : IInstalacionRepositorio
{
    public async Task<InstalacionGuardada> FijarSiFaltaAsync(
        ModoDeInstalacion modo, DateTimeOffset ahora, CancellationToken ct)
    {
        // ON CONFLICT DO NOTHING: si otro host ya la fijó (o la fija en este momento), gana el suyo.
        await db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO nucleo.instalacion (id, modo, fijada_en)
            VALUES ({InstalacionGuardada.IdUnico}, {modo.ToString()}, {ahora})
            ON CONFLICT (id) DO NOTHING
            """,
            ct);
        return await db.Instalacion.AsNoTracking().SingleAsync(ct);
    }

    public async Task<InstalacionGuardada?> ObtenerParaCambiarAsync(CancellationToken ct)
    {
        // La transacción la confirma la unidad de trabajo al guardar; si el caso de uso no guarda, se revierte.
        await db.Database.BeginTransactionAsync(ct);
        return await db.Instalacion
            .FromSql($"SELECT * FROM nucleo.instalacion FOR UPDATE")
            .SingleOrDefaultAsync(ct);
    }

    public void Agregar(InstalacionGuardada instalacion) => db.Instalacion.Add(instalacion);
}
