using Microsoft.EntityFrameworkCore;
using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Contratos.Folios;
using Zurqen.Nucleo.Dominio.Series;
using Zurqen.Nucleo.Infraestructura.Datos;

namespace Zurqen.Nucleo.Infraestructura.Series;

/// <summary>
/// Toma folios con un solo <c>UPDATE … RETURNING</c>, que bloquea la fila de la serie hasta que termine la transacción
/// (RF-NUC-09; S2, D4).
/// </summary>
public sealed class FoliadorEf(NucleoDbContext db) : IFoliador
{
    public async Task<Resultado<FolioTomado>> TomarSiguienteAsync(
        Guid serieId, TipoDocumento tipoDocumento, CancellationToken ct)
    {
        // Sin transacción, el folio se confirmaría aquí mismo y un documento que no se guarda dejaría un hueco.
        await db.Transaccion.IniciarAsync(ct);
        var tomados = await db.Database
            .SqlQuery<FolioTomado>(
                $"""
                UPDATE nucleo.series s
                SET siguiente_folio = s.siguiente_folio + 1
                FROM nucleo.sucursales u
                WHERE s.id = {serieId} AND s.tipo_documento = {tipoDocumento.ToString()} AND s.activa
                    AND u.id = s.sucursal_id AND u.activa
                RETURNING s.id AS serie_id, s.sucursal_id, s.prefijo, s.siguiente_folio - 1 AS folio
                """)
            .ToListAsync(ct);
        return tomados.Count == 1 ? tomados[0] : await ExplicarAsync(serieId, tipoDocumento, ct);
    }

    private async Task<Error> ExplicarAsync(Guid serieId, TipoDocumento tipoDocumento, CancellationToken ct)
    {
        var encontrada = await (
            from s in db.Series.AsNoTracking()
            join u in db.Sucursales on s.SucursalId equals u.Id
            where s.Id == serieId
            select new { Serie = s, Sucursal = u.Nombre }).SingleOrDefaultAsync(ct);
        if (encontrada is null)
        {
            return new ErrorNoEncontrado("La serie no existe.");
        }

        var serie = encontrada.Serie;
        if (serie.TipoDocumento != tipoDocumento)
        {
            return new ErrorDeRegla(
                $"La serie {serie.Prefijo} es de {serie.TipoDocumento.EnPlural()}, no de {tipoDocumento.EnPlural()}.");
        }

        return new ErrorDeConflicto(serie.Activa
            ? $"La sucursal {encontrada.Sucursal} está desactivada y no puede tomar folios."
            : $"La serie {serie.Prefijo} está desactivada y no puede tomar folios.");
    }
}
