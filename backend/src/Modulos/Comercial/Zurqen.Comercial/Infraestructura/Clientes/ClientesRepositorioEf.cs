using Microsoft.EntityFrameworkCore;
using Zurqen.Comercial.Aplicacion.Clientes;
using Zurqen.Comercial.Dominio.Clientes;
using Zurqen.Comercial.Infraestructura.Datos;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio;
using Zurqen.Compartido.Infraestructura;

namespace Zurqen.Comercial.Infraestructura.Clientes;

public sealed class ClientesRepositorioEf(ComercialDbContext db) : IClientesRepositorio
{
    public Task<Cliente?> ObtenerAsync(Guid id, CancellationToken ct) =>
        db.Clientes.AsNoTracking().Include(c => c.Direcciones).SingleOrDefaultAsync(c => c.Id == id, ct);

    public Task<Cliente?> ObtenerActivoParaCambiarAsync(Guid id, CancellationToken ct) =>
        db.Clientes.Include(c => c.Direcciones).SingleOrDefaultAsync(c => c.Id == id && c.Activo, ct);

    public async Task<IReadOnlyList<Cliente>> ListarActivosAsync(
        IReadOnlyList<string> palabras, SolicitudDePagina pagina, CancellationToken ct) =>
        await db.Clientes.AsNoTracking().Where(c => c.Activo).ConPalabras(palabras).Paginar(pagina).ToListAsync(ct);

    public Task<bool> ExisteRfcActivoAsync(Rfc rfc, Guid? exceptoId, CancellationToken ct) =>
        db.Clientes.AnyAsync(c => c.Activo && c.Rfc == rfc && c.Id != exceptoId, ct);

    public void Agregar(Cliente cliente) => db.Clientes.Add(cliente);

    public void AgregarDireccion(DireccionDeCliente direccion) => db.Set<DireccionDeCliente>().Add(direccion);
}
