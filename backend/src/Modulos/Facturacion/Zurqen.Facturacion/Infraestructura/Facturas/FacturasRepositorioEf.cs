using Microsoft.EntityFrameworkCore;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Infraestructura;
using Zurqen.Facturacion.Aplicacion.Archivos;
using Zurqen.Facturacion.Aplicacion.Facturas;
using Zurqen.Facturacion.Dominio.Cfdi;
using Zurqen.Facturacion.Dominio.Facturas;
using Zurqen.Facturacion.Infraestructura.Datos;
using Zurqen.Facturacion.Infraestructura.Timbrado;

namespace Zurqen.Facturacion.Infraestructura.Facturas;

public sealed class FacturasRepositorioEf(FacturacionDbContext db) : IFacturasRepositorio
{
    private IQueryable<Factura> Completas => db.Facturas
        .Include(f => f.Partidas).ThenInclude(p => p.Impuestos)
        .Include(f => f.VentasApartadas)
        .AsSplitQuery();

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

    public Task<FacturaTimbrada?> ObtenerTimbradaAsync(Guid facturaId, CancellationToken ct) =>
        (from t in db.Timbres
         where t.FacturaId == facturaId
         join f in db.Facturas on t.FacturaId equals f.Id
         join c in db.Comprobantes on t.ComprobanteId equals c.Id
         join p in db.CuentasDePac on f.CuentaDePacId equals p.Id
         select new FacturaTimbrada(
             f.PrefijoDeSerie! + f.Folio, f.FechaDeExpedicion!.Value, t.Uuid, t.Xml,
             c.ConObservaciones ? f.Observaciones : null, p.Ambiente, c.Logotipo, c.Textos))
        .SingleOrDefaultAsync(ct);

    public async Task<IReadOnlyDictionary<string, string?>> BuscarVentasApartadasAsync(
        Guid sucursalId, IReadOnlyCollection<string> folios, Guid? excepto, CancellationToken ct) =>
        await (from v in db.VentasApartadas
               where v.SucursalId == sucursalId && folios.Contains(v.Folio) && v.FacturaId != excepto
               join f in db.Facturas on v.FacturaId equals f.Id
               select new { v.Folio, Factura = f.Folio == null ? null : f.PrefijoDeSerie + f.Folio })
            .ToDictionaryAsync(v => v.Folio, v => (string?)v.Factura, ct);

    public void Agregar(Factura factura) => db.Facturas.Add(factura);

    public void Agregar(Comprobante comprobante) => db.Comprobantes.Add(comprobante);

    public void Eliminar(Factura factura) => db.Facturas.Remove(factura);
}
