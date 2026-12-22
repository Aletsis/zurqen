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
        IReadOnlyList<string> palabras, SolicitudDePagina pagina, CancellationToken ct)
    {
        var consulta = db.Clientes.AsNoTracking().Where(c => c.Activo);
        foreach (var palabra in palabras)
        {
            var patron = $"%{Escapar(palabra)}%";
            consulta = consulta.Where(c => EF.Functions.Like(c.Busqueda, patron, @"\"));
        }

        return await consulta.Paginar(pagina).ToListAsync(ct);
    }

    public Task<bool> ExisteRfcActivoAsync(Rfc rfc, Guid? exceptoId, CancellationToken ct) =>
        db.Clientes.AnyAsync(c => c.Activo && c.Rfc == rfc && c.Id != exceptoId, ct);

    public void Agregar(Cliente cliente) => db.Clientes.Add(cliente);

    public void AgregarDireccion(DireccionDeCliente direccion) => db.Set<DireccionDeCliente>().Add(direccion);

    /// <summary>
    /// Lo que se busca es texto literal: % no es comodín. El _ no hace falta escaparlo: la búsqueda normalizada lo
    /// convierte en espacio (<see cref="TextoDeBusqueda"/>).
    /// </summary>
    private static string Escapar(string palabra) =>
        palabra.Replace(@"\", @"\\").Replace("%", @"\%");
}
