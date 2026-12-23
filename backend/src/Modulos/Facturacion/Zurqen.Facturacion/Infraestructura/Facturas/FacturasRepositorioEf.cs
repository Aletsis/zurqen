using Microsoft.EntityFrameworkCore;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Infraestructura;
using Zurqen.Facturacion.Aplicacion.Facturas;
using Zurqen.Facturacion.Dominio.Cfdi;
using Zurqen.Facturacion.Dominio.Facturas;
using Zurqen.Facturacion.Infraestructura.Datos;
using Zurqen.Facturacion.Infraestructura.Timbrado;

namespace Zurqen.Facturacion.Infraestructura.Facturas;

public sealed class FacturasRepositorioEf(FacturacionDbContext db) : IFacturasRepositorio
{
    private IQueryable<Factura> Completas => db.Facturas.Include(f => f.Partidas).ThenInclude(p => p.Impuestos);

    public Task<Factura?> ObtenerAsync(Guid id, CancellationToken ct) =>
        Completas.AsNoTracking().SingleOrDefaultAsync(f => f.Id == id, ct);

    public async Task<Factura?> ObtenerParaCambiarAsync(Guid id, CancellationToken ct)
    {
        await db.Transaccion.IniciarAsync(ct);
        await db.Database.ExecuteSqlAsync($"SELECT 1 FROM facturacion.facturas WHERE id = {id} FOR UPDATE", ct);
        return await Completas.SingleOrDefaultAsync(f => f.Id == id, ct);
    }

    public async Task<IReadOnlyList<Factura>> ListarAsync(
        IReadOnlyList<string> palabras, bool porAtender, SolicitudDePagina pagina, CancellationToken ct) =>
        await (porAtender ? db.PorAtender() : db.Facturas.AsNoTracking()).ConPalabras(palabras).PaginarDesdeLaMasReciente(pagina).ToListAsync(ct);

    public Task<TimbreDto?> ObtenerTimbreAsync(Guid facturaId, CancellationToken ct) =>
        db.Timbres.Where(t => t.FacturaId == facturaId).Select(t => new TimbreDto(t.Uuid, t.Fecha)).SingleOrDefaultAsync(ct);

    public void Agregar(Factura factura) => db.Facturas.Add(factura);

    public void Agregar(Comprobante comprobante) => db.Comprobantes.Add(comprobante);

    public void Eliminar(Factura factura) => db.Facturas.Remove(factura);
}
