using Microsoft.EntityFrameworkCore;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Infraestructura;
using Zurqen.Nucleo.Aplicacion.Series;
using Zurqen.Nucleo.Contratos.Folios;
using Zurqen.Nucleo.Dominio.Series;
using Zurqen.Nucleo.Infraestructura.Datos;

namespace Zurqen.Nucleo.Infraestructura.Series;

public sealed class SeriesRepositorioEf(NucleoDbContext db) : ISeriesRepositorio
{
    public Task<Serie?> ObtenerAsync(Guid id, CancellationToken ct) =>
        db.Series.AsNoTracking().SingleOrDefaultAsync(s => s.Id == id, ct);

    public async Task<Serie?> ObtenerParaCambiarAsync(Guid id, CancellationToken ct)
    {
        await db.Transaccion.IniciarAsync(ct);
        return await db.Series
            .FromSql($"SELECT * FROM nucleo.series WHERE id = {id} FOR NO KEY UPDATE")
            .SingleOrDefaultAsync(ct);
    }

    public Task<bool> ExisteAsync(TipoDocumento tipoDocumento, Prefijo prefijo, Guid? exceptoId, CancellationToken ct) =>
        db.Series.AnyAsync(s => s.TipoDocumento == tipoDocumento && s.Prefijo == prefijo && s.Id != exceptoId, ct);

    public async Task<IReadOnlyList<Serie>> ListarAsync(
        Guid? sucursalId, SolicitudDePagina pagina, CancellationToken ct) =>
        await db.Series.AsNoTracking()
            .Where(s => sucursalId == null || s.SucursalId == sucursalId)
            .Paginar(pagina)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<Serie>> ListarActivasAsync(TipoDocumento tipoDocumento, CancellationToken ct) =>
        await db.Series.AsNoTracking()
            .Where(s => s.TipoDocumento == tipoDocumento && s.Activa)
            .OrderBy(s => s.Id)
            .ToListAsync(ct);

    public Task BloquearCambiosAsync(CancellationToken ct) => db.BloquearEmpresaAsync(ct);

    public Task<Serie?> ObtenerPredeterminadaAsync(
        Guid sucursalId, TipoDocumento tipoDocumento, CancellationToken ct) =>
        db.Series.AsNoTracking().SingleOrDefaultAsync(
            s => s.SucursalId == sucursalId && s.TipoDocumento == tipoDocumento && s.Predeterminada, ct);

    public Task<bool> HayOtraActivaAsync(Serie serie, CancellationToken ct) =>
        db.Series.AnyAsync(
            s => s.SucursalId == serie.SucursalId
                && s.TipoDocumento == serie.TipoDocumento
                && s.Activa
                && s.Id != serie.Id,
            ct);

    public Task QuitarPredeterminadaAsync(Guid id, CancellationToken ct) =>
        db.Series.Where(s => s.Id == id).ExecuteUpdateAsync(c => c.SetProperty(s => s.Predeterminada, false), ct);

    public void Agregar(Serie serie) => db.Series.Add(serie);
}
