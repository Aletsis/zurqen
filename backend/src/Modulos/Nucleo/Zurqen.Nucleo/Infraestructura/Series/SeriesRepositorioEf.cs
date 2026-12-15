using Microsoft.EntityFrameworkCore;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Infraestructura;
using Zurqen.Nucleo.Aplicacion.Series;
using Zurqen.Nucleo.Dominio.Series;
using Zurqen.Nucleo.Infraestructura.Datos;

namespace Zurqen.Nucleo.Infraestructura.Series;

public sealed class SeriesRepositorioEf(NucleoDbContext db) : ISeriesRepositorio
{
    public Task<Serie?> ObtenerAsync(Guid id, CancellationToken ct) =>
        db.Series.AsNoTracking().SingleOrDefaultAsync(s => s.Id == id, ct);

    public Task<bool> ExisteAsync(TipoDocumento tipoDocumento, Prefijo prefijo, CancellationToken ct) =>
        db.Series.AnyAsync(s => s.TipoDocumento == tipoDocumento && s.Prefijo == prefijo, ct);

    public async Task<IReadOnlyList<Serie>> ListarAsync(SolicitudDePagina pagina, CancellationToken ct) =>
        await db.Series.AsNoTracking().Paginar(pagina).ToListAsync(ct);

    public void Agregar(Serie serie) => db.Series.Add(serie);
}
