using Microsoft.EntityFrameworkCore;
using Zurqen.Facturacion.Aplicacion.Pac;
using Zurqen.Facturacion.Dominio.Pac;
using Zurqen.Facturacion.Infraestructura.Datos;

namespace Zurqen.Facturacion.Infraestructura.Pac;

public sealed class CuentasDePacRepositorioEf(FacturacionDbContext db) : ICuentasDePacRepositorio
{
    public Task<CuentaDePac?> ObtenerActivaAsync(CancellationToken ct) =>
        db.CuentasDePac.AsNoTracking().SingleOrDefaultAsync(c => c.Activa, ct);

    public async Task<CuentaDePac?> ObtenerActivaParaEmitirAsync(CancellationToken ct)
    {
        await db.Transaccion.IniciarAsync(ct);
        // Todas y no solo la activa: si otra persona la está cambiando, después de esperarla la activa es otra.
        await db.Database.ExecuteSqlAsync($"SELECT 1 FROM facturacion.cuentas_de_pac ORDER BY id FOR SHARE", ct);
        return await ObtenerActivaAsync(ct);
    }

    public Task<CuentaDePac> ObtenerAsync(Guid id, CancellationToken ct) =>
        db.CuentasDePac.AsNoTracking().SingleAsync(c => c.Id == id, ct);

    public async Task<IReadOnlyList<CuentaDePac>> ListarParaCambiarAsync(CancellationToken ct)
    {
        await db.Transaccion.IniciarAsync(ct);
        // En orden: dos que las bloquean a la vez se esperan, en lugar de estorbarse.
        await db.Database.ExecuteSqlAsync($"SELECT 1 FROM facturacion.cuentas_de_pac ORDER BY id FOR UPDATE", ct);
        return await db.CuentasDePac.OrderBy(c => c.Id).ToListAsync(ct);
    }

    public void Agregar(CuentaDePac cuenta) => db.CuentasDePac.Add(cuenta);
}
