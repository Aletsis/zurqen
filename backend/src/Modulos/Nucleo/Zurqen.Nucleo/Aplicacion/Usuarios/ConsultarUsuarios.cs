using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Dominio.Funciones;
using Zurqen.Nucleo.Dominio.Usuarios;

namespace Zurqen.Nucleo.Aplicacion.Usuarios;

/// <summary>Personas de la empresa activa, activas o no, en orden de alta (RF-NUC-03).</summary>
public sealed record ListarUsuarios(string? Cursor, int? Limite);

public sealed record ObtenerUsuario(Guid UsuarioId);

/// <summary>Las funciones que se pueden asignar en la empresa activa, para quien administra usuarios.</summary>
public sealed record ListarFuncionesAsignables;

/// <summary>
/// Una función de la empresa. <paramref name="EsDireccion"/>: la de sistema, que solo da o quita alguien de Dirección.
/// </summary>
public sealed record FuncionAsignableDto(Guid Id, string Nombre, bool EsDireccion);

public sealed class ListarUsuariosManejador(IMembresiasRepositorio membresias, PersonasDeLaEmpresa personas)
    : IManejador<ListarUsuarios, Pagina<UsuarioDeEmpresaDto>>
{
    public async Task<Resultado<Pagina<UsuarioDeEmpresaDto>>> ManejarAsync(ListarUsuarios consulta, CancellationToken ct)
    {
        var solicitud = SolicitudDePagina.Crear(consulta.Cursor, consulta.Limite);
        if (solicitud.Error is { } invalida)
        {
            return invalida;
        }

        var leidas = await membresias.ListarPersonasAsync(personas.EmpresaId, solicitud.Valor, ct);
        var funciones = await personas.FuncionesAsync(ct);
        return Pagina.Crear(
            leidas, solicitud.Valor, p => p.Usuario.Id, p => UsuarioDeEmpresaDto.Desde(p, funciones));
    }
}

public sealed class ObtenerUsuarioManejador(PersonasDeLaEmpresa personas)
    : IManejador<ObtenerUsuario, UsuarioDeEmpresaDto>
{
    public async Task<Resultado<UsuarioDeEmpresaDto>> ManejarAsync(ObtenerUsuario consulta, CancellationToken ct)
    {
        if (await personas.ObtenerAsync(consulta.UsuarioId, ct) is not { } persona)
        {
            return new ErrorNoEncontrado(MensajesDeUsuarios.NoExiste);
        }

        return UsuarioDeEmpresaDto.Desde(persona, await personas.FuncionesAsync(ct));
    }
}

/// <summary>
/// Quien administra usuarios puede no tener ConfigurarPermisos, así que no lee <c>GET /permisos</c>: esta consulta solo
/// regresa nombre e id, en <see cref="Funcion.EnOrden"/>.
/// </summary>
public sealed class ListarFuncionesAsignablesManejador(PersonasDeLaEmpresa personas)
    : IManejador<ListarFuncionesAsignables, IReadOnlyList<FuncionAsignableDto>>
{
    public async Task<Resultado<IReadOnlyList<FuncionAsignableDto>>> ManejarAsync(
        ListarFuncionesAsignables consulta, CancellationToken ct)
    {
        var funciones = await personas.FuncionesAsync(ct);
        return Resultado<IReadOnlyList<FuncionAsignableDto>>.Exito(
            funciones.Select(f => new FuncionAsignableDto(f.Id, f.Nombre, f.EsDireccion)).ToList());
    }
}
