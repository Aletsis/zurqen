using Microsoft.EntityFrameworkCore;
using Zurqen.Facturacion.Aplicacion.Timbrado;
using Zurqen.Facturacion.Dominio.Cfdi;
using Zurqen.Facturacion.Dominio.Pac;
using Zurqen.Facturacion.Infraestructura.Datos;

namespace Zurqen.Facturacion.Infraestructura.Timbrado;

public sealed class TimbradoRepositorioEf(FacturacionDbContext db) : ITimbradoRepositorio
{
    public async Task<FacturaEnTurno?> TomarSiguienteAsync(DateTimeOffset ahora, CancellationToken ct)
    {
        await EmpezarAsync(ct);
        var ids = await db.Database.SqlQuery<Guid>($"""
            SELECT f.id AS "Value"
            FROM facturacion.facturas f
            JOIN facturacion.cuentas_de_pac c ON c.id = f.cuenta_de_pac_id
            WHERE f.proximo_intento_en <= {ahora}
              AND (f.intento_en_curso_hasta IS NULL OR f.intento_en_curso_hasta <= {ahora})
              AND (c.pausada_en IS NULL OR (f.estado = 'PorTimbrar' AND f.vence_en <= {ahora}))
            ORDER BY f.proximo_intento_en, f.id
            LIMIT 1
            FOR UPDATE OF f SKIP LOCKED
            """).ToListAsync(ct);
        return ids is [var id] ? await LeerAsync(id, ct) : null;
    }

    public async Task<FacturaEnTurno> ObtenerParaResolverAsync(Guid facturaId, CancellationToken ct)
    {
        await EmpezarAsync(ct);
        await db.Database.ExecuteSqlAsync($"SELECT 1 FROM facturacion.facturas WHERE id = {facturaId} FOR UPDATE", ct);
        await db.Database.ExecuteSqlAsync($"""
            SELECT 1 FROM facturacion.cuentas_de_pac
            WHERE id = (SELECT cuenta_de_pac_id FROM facturacion.facturas WHERE id = {facturaId}) FOR UPDATE
            """, ct);
        return await LeerAsync(facturaId, ct);
    }

    public async Task<CuentaDePac> ObtenerCuentaParaCambiarAsync(Guid id, CancellationToken ct)
    {
        await db.Transaccion.IniciarAsync(ct);
        await db.Database.ExecuteSqlAsync($"SELECT 1 FROM facturacion.cuentas_de_pac WHERE id = {id} FOR UPDATE", ct);
        return await db.CuentasDePac.SingleAsync(c => c.Id == id, ct);
    }

    public async Task<IReadOnlyList<CuentaDePac>> ListarCuentasTerminadasAsync(CancellationToken ct)
    {
        await EmpezarAsync(ct);
        await db.Database.ExecuteSqlAsync($"""
            SELECT 1 FROM facturacion.cuentas_de_pac
            WHERE NOT activa AND secreto_sobre IS NOT NULL ORDER BY id FOR UPDATE
            """, ct);
        return await db.CuentasDePac
            .Where(c => !c.Activa && c.Secreto != null)
            .Where(c => !db.Facturas.Any(f => f.CuentaDePacId == c.Id && f.ProximoIntentoEn != null))
            .ToListAsync(ct);
    }

    public void Agregar(Timbre timbre) => db.Timbres.Add(timbre);

    /// <summary>Sin lo que ya se había leído: EF regresaría esa copia y no lo que hay ahora en la base.</summary>
    private Task EmpezarAsync(CancellationToken ct)
    {
        db.ChangeTracker.Clear();
        return db.Transaccion.IniciarAsync(ct);
    }

    private async Task<FacturaEnTurno> LeerAsync(Guid facturaId, CancellationToken ct)
    {
        var factura = await db.Facturas.SingleAsync(f => f.Id == facturaId, ct);
        var cuenta = await db.CuentasDePac.SingleAsync(c => c.Id == factura.CuentaDePacId, ct);
        var comprobante = await db.Comprobantes.SingleAsync(c => c.FacturaId == facturaId && c.Numero == factura.Sellados, ct);
        return new FacturaEnTurno(factura, cuenta, comprobante);
    }
}
