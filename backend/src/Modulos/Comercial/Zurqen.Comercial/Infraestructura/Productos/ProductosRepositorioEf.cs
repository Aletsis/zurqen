using Microsoft.EntityFrameworkCore;
using Zurqen.Comercial.Aplicacion.Productos;
using Zurqen.Comercial.Dominio.Productos;
using Zurqen.Comercial.Infraestructura.Datos;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Infraestructura;

namespace Zurqen.Comercial.Infraestructura.Productos;

public sealed class ProductosRepositorioEf(ComercialDbContext db) : IProductosRepositorio
{
    public async Task<IReadOnlyList<Producto>> ObtenerAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct) =>
        await db.Productos.AsNoTracking().Where(p => ids.Contains(p.Id)).ToListAsync(ct);

    public Task<Producto?> ObtenerActivoParaCambiarAsync(Guid id, CancellationToken ct) =>
        db.Productos.SingleOrDefaultAsync(p => p.Id == id && p.Activo, ct);

    public async Task<IReadOnlyList<Producto>> ListarActivosAsync(
        IReadOnlyList<string> palabras, SolicitudDePagina pagina, CancellationToken ct) =>
        await db.Productos.AsNoTracking().Where(p => p.Activo).ConPalabras(palabras).Paginar(pagina).ToListAsync(ct);

    public void Agregar(Producto producto) => db.Productos.Add(producto);
}
