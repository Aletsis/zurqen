using Microsoft.EntityFrameworkCore;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Nucleo.Aplicacion.Bitacora;
using Zurqen.Nucleo.Dominio.Bitacora;
using Zurqen.Nucleo.Infraestructura.Datos;

namespace Zurqen.Nucleo.Infraestructura.Bitacora;

public sealed class BitacoraRepositorioEf(NucleoDbContext db) : IBitacoraRepositorio
{
    public async Task<IReadOnlyList<RegistroConUsuario>> ListarAsync(
        FiltroDeBitacora filtro, SolicitudDePagina pagina, CancellationToken ct)
    {
        var registros = db.Bitacora.AsNoTracking();
        if (filtro.UsuarioId is { } usuarioId)
        {
            registros = registros.Where(r => r.UsuarioId == usuarioId
                || (r.Entidad == AccionesDelNucleo.EntidadUsuario && r.EntidadId == usuarioId));
        }

        if (filtro.Accion is { } accion)
        {
            registros = registros.Where(r => r.Accion == accion);
        }

        if (filtro.Desde is { } desde)
        {
            registros = registros.Where(r => r.CreadoEn >= desde);
        }

        if (filtro.Hasta is { } hasta)
        {
            registros = registros.Where(r => r.CreadoEn < hasta);
        }

        // Lo más reciente primero: el id (UUID v7) sigue el orden de alta.
        if (pagina.DespuesDe is { } despuesDe)
        {
            registros = registros.Where(r => r.Id < despuesDe);
        }

        var leidos = await (
                from r in registros
                join u in db.Usuarios on r.UsuarioId equals u.Id into usuarios
                from u in usuarios.DefaultIfEmpty()
                join a in db.Usuarios
                    on new { Id = r.EntidadId, Entidad = r.Entidad }
                    equals new { Id = (Guid?)a.Id, Entidad = AccionesDelNucleo.EntidadUsuario } into afectadas
                from a in afectadas.DefaultIfEmpty()
                orderby r.Id descending
                // Stryker disable Conditional : mutantes equivalentes; en el LEFT JOIN de SQL la columna ya es NULL sin
                // fila, y el "== null" solo existe para el análisis de nulos de C#.
                select new
                {
                    Registro = r,
                    Nombre = u == null ? null : u.Nombre,
                    Correo = u == null ? null : u.Correo,
                    NombreAfectada = a == null ? null : a.Nombre,
                    CorreoAfectada = a == null ? null : a.Correo,
                })
                // Stryker restore Conditional
            .Take(pagina.CantidadALeer)
            .ToListAsync(ct);
        return leidos
            .Select(l => new RegistroConUsuario(
                l.Registro, l.Nombre, l.Correo?.Valor, l.NombreAfectada, l.CorreoAfectada?.Valor))
            .ToList();
    }

    public async Task<IReadOnlyList<PersonaDeLaBitacora>> ListarPersonasAsync(Guid empresaId, CancellationToken ct)
    {
        // RLS de membresías también deja ver las propias en otras empresas: se filtra por la empresa activa.
        var leidas = await (
                from m in db.Membresias.AsNoTracking()
                join u in db.Usuarios.AsNoTracking() on m.UsuarioId equals u.Id
                where m.EmpresaId == empresaId
                orderby u.Nombre, u.Id
                select new { u.Id, u.Nombre, u.Correo })
            .ToListAsync(ct);
        return leidas.Select(p => new PersonaDeLaBitacora(p.Id, p.Nombre, p.Correo.Valor)).ToList();
    }

    public async Task<IReadOnlyList<string>> ListarAccionesAsync(CancellationToken ct) =>
        await db.Bitacora.AsNoTracking().Select(r => r.Accion).Distinct().OrderBy(a => a).ToListAsync(ct);
}
