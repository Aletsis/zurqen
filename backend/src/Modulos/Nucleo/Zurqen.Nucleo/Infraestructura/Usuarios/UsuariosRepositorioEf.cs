using Microsoft.EntityFrameworkCore;
using Zurqen.Compartido.Dominio;
using Zurqen.Compartido.Infraestructura;
using Zurqen.Nucleo.Aplicacion.Usuarios;
using Zurqen.Nucleo.Dominio.Usuarios;
using Zurqen.Nucleo.Infraestructura.Datos;

namespace Zurqen.Nucleo.Infraestructura.Usuarios;

public sealed class UsuariosRepositorioEf(NucleoDbContext db, UsuarioActual usuarioActual) : IUsuariosRepositorio
{
    public Task<Usuario?> ObtenerAsync(Guid id, CancellationToken ct) =>
        db.Usuarios.SingleOrDefaultAsync(u => u.Id == id, ct);

    public async Task<bool> ExisteCorreoAsync(CorreoElectronico correo, CancellationToken ct) =>
        await BuscarIdAsync(correo, ct) is not null;

    public async Task<Usuario?> ObtenerParaInicioDeSesionAsync(CorreoElectronico correo, CancellationToken ct)
    {
        if (await BuscarIdAsync(correo, ct) is not { } id)
        {
            return null;
        }

        usuarioActual.Establecer(id);
        return await ObtenerAsync(id, ct);
    }

    public void Agregar(Usuario usuario) => db.Usuarios.Add(usuario);

    /// <summary>
    /// Antes de iniciar sesión RLS no deja ver ninguna fila de <c>usuarios</c>: la función, SECURITY DEFINER, regresa
    /// solo el id de la persona con ese correo (S1, D4).
    /// </summary>
    private async Task<Guid?> BuscarIdAsync(CorreoElectronico correo, CancellationToken ct)
    {
        var ids = await db.Database
            .SqlQuery<Guid>($"SELECT id AS \"Value\" FROM nucleo.buscar_usuario_para_inicio_de_sesion({correo.Valor})")
            .ToListAsync(ct);
        return ids.Count > 0 ? ids[0] : null;
    }
}
