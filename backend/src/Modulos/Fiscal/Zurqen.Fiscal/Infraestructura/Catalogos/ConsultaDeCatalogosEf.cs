using Microsoft.EntityFrameworkCore;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio;
using Zurqen.Compartido.Dominio.CatalogosSat;
using Zurqen.Compartido.Infraestructura;
using Zurqen.Fiscal.Aplicacion.Catalogos;
using Zurqen.Fiscal.Dominio.Catalogos;
using Zurqen.Fiscal.Infraestructura.Datos;

namespace Zurqen.Fiscal.Infraestructura.Catalogos;

public sealed class ConsultaDeCatalogosEf(FiscalDbContext db) : IConsultaDeCatalogos
{
    public async Task<IReadOnlyList<ClaveDeCatalogo>> ListarAsync(
        CatalogoSat catalogo,
        IReadOnlyList<string> palabras,
        DateOnly? vigentesAl,
        SolicitudDePagina pagina,
        CancellationToken ct)
    {
        var consulta = db.Claves.AsNoTracking().Where(c => c.Catalogo == catalogo);
        foreach (var palabra in palabras)
        {
            var patron = $"%{Escapar(palabra)}%";
            consulta = consulta.Where(c => EF.Functions.Like(c.Busqueda, patron, @"\"));
        }

        if (vigentesAl is { } fecha)
        {
            consulta = Vigentes(consulta, fecha);
        }

        return await consulta.Paginar(pagina).ToListAsync(ct);
    }

    public async Task<IReadOnlyList<ClaveDeCatalogo>> ObtenerVigentesAsync(
        CatalogoSat catalogo, string clave, DateOnly fecha, CancellationToken ct) =>
        await Vigentes(db.Claves.AsNoTracking().Where(c => c.Catalogo == catalogo && c.Clave == clave), fecha)
            .OrderBy(c => c.Id)
            .ToListAsync(ct);

    private static IQueryable<ClaveDeCatalogo> Vigentes(IQueryable<ClaveDeCatalogo> consulta, DateOnly fecha) =>
        consulta.Where(c => c.VigenteDesde <= fecha && (c.VigenteHasta == null || c.VigenteHasta >= fecha));

    /// <summary>
    /// Lo que se busca es texto literal: % no es comodín. El _ no hace falta escaparlo: la búsqueda normalizada lo
    /// convierte en espacio (<see cref="TextoDeBusqueda"/>).
    /// </summary>
    private static string Escapar(string palabra) =>
        palabra.Replace(@"\", @"\\").Replace("%", @"\%");
}
