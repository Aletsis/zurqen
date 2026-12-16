using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Dominio.Usuarios;

namespace Zurqen.Nucleo.Aplicacion.Usuarios;

/// <summary>Personas de la empresa activa, activas o no, en orden de alta (RF-NUC-03).</summary>
public sealed record ListarUsuarios(string? Cursor, int? Limite);

public sealed record ObtenerUsuario(Guid UsuarioId);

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
