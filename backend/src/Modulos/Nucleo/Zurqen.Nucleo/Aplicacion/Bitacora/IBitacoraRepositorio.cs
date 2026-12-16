using Zurqen.Compartido.Aplicacion;
using Zurqen.Nucleo.Dominio.Bitacora;

namespace Zurqen.Nucleo.Aplicacion.Bitacora;

/// <summary>Filtros de la consulta; los que son null no filtran. <paramref name="Hasta"/> no se incluye.</summary>
public sealed record FiltroDeBitacora(Guid? UsuarioId, string? Accion, DateTimeOffset? Desde, DateTimeOffset? Hasta);

/// <summary>
/// Un registro con el nombre y el correo de quien lo hizo; null si fue un comando de consola o si la persona ya no
/// es visible en la empresa activa.
/// </summary>
public sealed record RegistroConUsuario(RegistroDeBitacora Registro, string? Nombre, string? Correo);

/// <summary>Lectura de la bitácora de la empresa activa (RLS). Para escribir, <c>IBitacora</c>.</summary>
public interface IBitacoraRepositorio
{
    /// <summary>Del más reciente al más antiguo; <see cref="SolicitudDePagina.DespuesDe"/> es el último ya entregado.</summary>
    Task<IReadOnlyList<RegistroConUsuario>> ListarAsync(
        FiltroDeBitacora filtro, SolicitudDePagina pagina, CancellationToken ct);
}
