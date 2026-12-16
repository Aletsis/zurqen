using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Aplicacion.Empresas;
using Zurqen.Nucleo.Aplicacion.Usuarios;
using Zurqen.Nucleo.Dominio.Usuarios;

namespace Zurqen.Nucleo.Aplicacion.Sesion;

/// <summary>La sesión de la petición: quién es, en qué empresa y con qué funciones.</summary>
public sealed record ObtenerSesion;

public sealed record UsuarioDeSesionDto(Guid Id, string Correo, string Nombre);

public sealed record EmpresaDeSesionDto(Guid Id, string Rfc, string RazonSocial);

/// <summary>
/// Se lee en cada petición (no viaja en la cookie), así que un cambio de funciones aplica en el siguiente clic.
/// Los permisos llegan con RF-NUC-03 (PR 6).
/// </summary>
public sealed record SesionDto(
    UsuarioDeSesionDto Usuario,
    EmpresaDeSesionDto Empresa,
    IReadOnlyList<Funcion> Funciones,
    bool DebeCambiarContrasena,
    SegundoFactorDeSesionDto SegundoFactor);

/// <summary>
/// RF-NUC-02. <paramref name="DebeActivar"/>: su función lo exige y no lo tiene, así que solo puede activarlo.
/// </summary>
public sealed record SegundoFactorDeSesionDto(
    bool Activo,
    bool Obligatorio,
    bool DebeActivar,
    int CodigosDeRecuperacionRestantes);

public sealed class ObtenerSesionManejador(
    IUsuarioActual usuarioActual,
    IEmpresaActual empresaActual,
    IUsuariosRepositorio usuarios,
    IMembresiasRepositorio membresias,
    IEmpresasRepositorio empresas,
    IAutenticador autenticador)
    : IManejador<ObtenerSesion, SesionDto>
{
    public async Task<Resultado<SesionDto>> ManejarAsync(ObtenerSesion consulta, CancellationToken ct)
    {
        if (usuarioActual.UsuarioId is not { } usuarioId || empresaActual.EmpresaId is not { } empresaId)
        {
            return new ErrorDeAutenticacion(MensajesDeSesion.SesionNoValida);
        }

        var usuario = await usuarios.ObtenerAsync(usuarioId, ct);
        var membresia = await membresias.ObtenerAsync(empresaId, usuarioId, ct);
        var empresa = await empresas.ObtenerAsync(empresaId, ct);

        // Desactivada después de entrar: la cookie sigue siendo auténtica, pero ya no da acceso.
        if (usuario is not { Activo: true } || membresia is not { Activa: true } || empresa is null)
        {
            await autenticador.CerrarSesionAsync();
            return new ErrorDeAutenticacion(MensajesDeSesion.SesionNoValida);
        }

        return new SesionDto(
            new UsuarioDeSesionDto(usuario.Id, usuario.Correo.Valor, usuario.Nombre),
            new EmpresaDeSesionDto(empresa.Id, empresa.Rfc, empresa.RazonSocial),
            membresia.Funciones,
            usuario.DebeCambiarContrasena,
            new SegundoFactorDeSesionDto(
                usuario.SegundoFactorActivo,
                ReglaDeSegundoFactor.EsObligatorio(membresia.Funciones, ReglaDeSegundoFactor.SinAjustes),
                ReglaDeSegundoFactor.DebeActivar(usuario, membresia, ReglaDeSegundoFactor.SinAjustes),
                usuario.CodigosDeRecuperacion.Count));
    }
}
