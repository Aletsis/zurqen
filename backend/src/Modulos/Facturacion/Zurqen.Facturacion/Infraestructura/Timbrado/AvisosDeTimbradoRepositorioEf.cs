using Microsoft.EntityFrameworkCore;
using Zurqen.Facturacion.Aplicacion.Timbrado;
using Zurqen.Facturacion.Dominio.Facturas;
using Zurqen.Facturacion.Infraestructura.Datos;

namespace Zurqen.Facturacion.Infraestructura.Timbrado;

public sealed class AvisosDeTimbradoRepositorioEf(FacturacionDbContext db) : IAvisosDeTimbradoRepositorio
{
    public Task<int> ContarPorAtenderAsync(CancellationToken ct) => db.PorAtender().CountAsync(ct);

    public async Task<IReadOnlyList<string>> ListarPausasAsync(CancellationToken ct) =>
        await db.CuentasDePac
            .Where(c => c.MotivoDePausa != null && db.Facturas.Any(f => f.CuentaDePacId == c.Id && f.ProximoIntentoEn != null))
            .Select(c => c.MotivoDePausa!)
            .Distinct()
            .OrderBy(m => m)
            .ToListAsync(ct);

    public async Task<int> ContarEnEsperaAsync(CancellationToken ct)
    {
        await db.Transaccion.IniciarAsync(ct);
        await db.Database.ExecuteSqlAsync($"SELECT 1 FROM facturacion.cuentas_de_pac ORDER BY id FOR UPDATE", ct);
        return await db.Facturas.CountAsync(f => f.ProximoIntentoEn != null, ct);
    }
}

internal static class ConsultasDeTimbrado
{
    /// <summary>Rechazadas, vencidas y las que esperan a que alguien arregle la cuenta del PAC (RF-FAC-11).</summary>
    public static IQueryable<Factura> PorAtender(this FacturacionDbContext db) =>
        db.Facturas.AsNoTracking().Where(f =>
            f.Estado == EstadoDeFactura.Rechazada
            || f.Estado == EstadoDeFactura.Vencida
            || (f.ProximoIntentoEn != null
                && db.CuentasDePac.Any(c => c.Id == f.CuentaDePacId && c.MotivoDePausa != null)));
}
