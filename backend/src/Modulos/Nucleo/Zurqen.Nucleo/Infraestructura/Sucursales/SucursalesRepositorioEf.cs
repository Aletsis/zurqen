using Microsoft.EntityFrameworkCore;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Infraestructura;
using Zurqen.Nucleo.Aplicacion.Sucursales;
using Zurqen.Nucleo.Dominio.Sucursales;
using Zurqen.Nucleo.Infraestructura.Datos;

namespace Zurqen.Nucleo.Infraestructura.Sucursales;

public sealed class SucursalesRepositorioEf(NucleoDbContext db) : ISucursalesRepositorio
{
    public Task<Sucursal?> ObtenerAsync(Guid id, CancellationToken ct) =>
        db.Sucursales.AsNoTracking().SingleOrDefaultAsync(s => s.Id == id, ct);

    public Task<Sucursal?> ObtenerParaCambiarAsync(Guid id, CancellationToken ct) =>
        db.Sucursales.SingleOrDefaultAsync(s => s.Id == id, ct);

    public async Task<IReadOnlyList<Sucursal>> ListarAsync(SolicitudDePagina pagina, CancellationToken ct) =>
        await db.Sucursales.AsNoTracking().Paginar(pagina).ToListAsync(ct);

    public async Task<IReadOnlyList<Sucursal>> ListarActivasAsync(CancellationToken ct) =>
        await db.Sucursales.AsNoTracking().Where(s => s.Activa).OrderBy(s => s.Id).ToListAsync(ct);

    public Task<bool> ExisteClaveAsync(string clave, Guid? exceptoId, CancellationToken ct) =>
        db.Sucursales.AnyAsync(s => s.Clave == clave && s.Id != exceptoId, ct);

    public Task BloquearEstadosAsync(CancellationToken ct) => db.BloquearEmpresaAsync(ct);

    public Task<bool> HayOtraActivaAsync(Guid id, CancellationToken ct) =>
        db.Sucursales.AnyAsync(s => s.Activa && s.Id != id, ct);

    public void Agregar(Sucursal sucursal) => db.Sucursales.Add(sucursal);
}
