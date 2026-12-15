using Microsoft.EntityFrameworkCore;
using Zurqen.Nucleo.Aplicacion.Usuarios;
using Zurqen.Nucleo.Dominio.Usuarios;
using Zurqen.Nucleo.Infraestructura.Datos;

namespace Zurqen.Nucleo.Infraestructura.Usuarios;

public sealed class MembresiasRepositorioEf(NucleoDbContext db) : IMembresiasRepositorio
{
    public Task<Membresia?> ObtenerAsync(Guid empresaId, Guid usuarioId, CancellationToken ct) =>
        db.Membresias.SingleOrDefaultAsync(m => m.EmpresaId == empresaId && m.UsuarioId == usuarioId, ct);

    public async Task<IReadOnlyList<Membresia>> ListarActivasAsync(Guid usuarioId, CancellationToken ct) =>
        await db.Membresias.Where(m => m.UsuarioId == usuarioId && m.Activa).OrderBy(m => m.Id).ToListAsync(ct);

    public void Agregar(Membresia membresia) => db.Membresias.Add(membresia);
}
