using Microsoft.EntityFrameworkCore;
using Zurqen.Compartido.Aplicacion;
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

    public async Task<IReadOnlyList<PersonaDeLaEmpresa>> ListarPersonasAsync(
        Guid empresaId, SolicitudDePagina pagina, CancellationToken ct)
    {
        var consulta =
            from m in db.Membresias.AsNoTracking()
            where m.EmpresaId == empresaId
            join u in db.Usuarios.AsNoTracking() on m.UsuarioId equals u.Id
            select new { Usuario = u, Membresia = m };
        if (pagina.DespuesDe is { } despuesDe)
        {
            consulta = consulta.Where(x => x.Usuario.Id > despuesDe);
        }

        var leidas = await consulta.OrderBy(x => x.Usuario.Id).Take(pagina.CantidadALeer).ToListAsync(ct);
        return leidas.Select(x => new PersonaDeLaEmpresa(x.Usuario, x.Membresia)).ToList();
    }

    /// <summary>
    /// Abre una transacción, si no la hay, y bloquea la fila de la función con <c>FOR UPDATE</c>: otro cambio de
    /// personas en la misma empresa espera hasta que <see cref="UnidadDeTrabajoEf"/> confirme. En READ COMMITTED cada
    /// consulta ve lo confirmado antes de ella, así que la lectura posterior ya incluye el cambio que se esperó.
    /// </summary>
    public async Task<IReadOnlySet<Guid>> BloquearDireccionAsync(Guid funcionId, CancellationToken ct)
    {
        if (db.Database.CurrentTransaction is null)
        {
            await db.Database.BeginTransactionAsync(ct);
        }

        await db.Database.ExecuteSqlAsync($"SELECT 1 FROM nucleo.funciones WHERE id = {funcionId} FOR UPDATE", ct);
        var ids = await db.Membresias
            .Where(m => m.Activa
                && m.Funciones.Any(f => f.FuncionId == funcionId)
                && db.Usuarios.Any(u => u.Id == m.UsuarioId && u.Activo))
            .Select(m => m.UsuarioId)
            .ToListAsync(ct);
        return ids.ToHashSet();
    }

    public async Task<bool> TieneOtrasEmpresasAsync(Guid usuarioId, CancellationToken ct)
    {
        var respuesta = await db.Database
            .SqlQuery<bool>($"SELECT nucleo.tiene_membresias_en_otras_empresas({usuarioId}) AS \"Value\"")
            .ToListAsync(ct);
        return respuesta.Single();
    }

    public Task<bool> ExisteNumeroDeEmpleadoAsync(
        Guid empresaId, NumeroDeEmpleado numero, Guid? exceptoUsuarioId, CancellationToken ct) =>
        db.Membresias.AnyAsync(
            m => m.EmpresaId == empresaId && m.NumeroDeEmpleado == numero && m.UsuarioId != exceptoUsuarioId, ct);

    public void Agregar(Membresia membresia) => db.Membresias.Add(membresia);
}
