using Zurqen.Compartido.Aplicacion;
using Zurqen.Nucleo.Dominio.Bitacora;

namespace Zurqen.Nucleo.Aplicacion.Bitacora;

/// <summary>
/// Filtros de la consulta; los que son null no filtran. <paramref name="UsuarioId"/> trae lo que la persona hizo y lo
/// que se hizo sobre ella (registros de la entidad usuario con su id). <paramref name="Hasta"/> no se incluye.
/// </summary>
public sealed record FiltroDeBitacora(Guid? UsuarioId, string? Accion, DateTimeOffset? Desde, DateTimeOffset? Hasta);

/// <summary>
/// Un registro con el nombre y el correo de quien lo hizo y, si la acción fue sobre una persona, los de ella. Son null
/// si fue un comando de consola, si la acción no es sobre una persona o si la persona ya no es visible en la empresa
/// activa.
/// </summary>
public sealed record RegistroConUsuario(
    RegistroDeBitacora Registro,
    string? Nombre,
    string? Correo,
    string? NombreDeLaPersonaAfectada = null,
    string? CorreoDeLaPersonaAfectada = null);

/// <summary>Una persona con membresía en la empresa activa, activa o no.</summary>
public sealed record PersonaDeLaBitacora(Guid Id, string Nombre, string Correo);

/// <summary>Lectura de la bitácora de la empresa activa (RLS). Para escribir, <c>IBitacora</c>.</summary>
public interface IBitacoraRepositorio
{
    /// <summary>Del más reciente al más antiguo; <see cref="SolicitudDePagina.DespuesDe"/> es el último ya entregado.</summary>
    Task<IReadOnlyList<RegistroConUsuario>> ListarAsync(
        FiltroDeBitacora filtro, SolicitudDePagina pagina, CancellationToken ct);

    /// <summary>Las personas de la empresa, activas o no, por nombre.</summary>
    Task<IReadOnlyList<PersonaDeLaBitacora>> ListarPersonasAsync(Guid empresaId, CancellationToken ct);

    /// <summary>Las acciones distintas que hay en la bitácora de la empresa activa, en orden alfabético.</summary>
    Task<IReadOnlyList<string>> ListarAccionesAsync(CancellationToken ct);
}
